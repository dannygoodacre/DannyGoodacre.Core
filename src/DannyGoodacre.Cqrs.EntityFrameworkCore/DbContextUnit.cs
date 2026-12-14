using DannyGoodacre.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;

namespace DannyGoodacre.Cqrs.EntityFrameworkCore;

/// <summary>
/// Provides state persistence and transaction management using Entity Framework Core.
/// </summary>
/// <typeparam name="TDbContext">The type of the underlying <see cref="DbContext"/>.</typeparam>
/// <param name="context">The database context instance to manage.</param>
public sealed class DbContextUnit<TDbContext>(TDbContext context) : ITransactionUnit
    where TDbContext : DbContext
{
    private int _savepointCount;

    private bool _transactionDoomed;

    /// <inheritdoc/>
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        => context.SaveChangesAsync(cancellationToken);

    /// <inheritdoc/>
    public bool HasActiveTransaction => context.Database.CurrentTransaction is not null;

    /// <inheritdoc/>
    /// <remarks>
    /// Integrates EF Core's <see cref="IExecutionStrategy"/> to support execution resilience and retries.
    /// If an ambient transaction is active, the operation executes within it behind a savepoint. On failure or
    /// exception, the transaction rolls back to the savepoint, and the change tracker returns to the state it had
    /// before the operation, so the caller's pending changes are kept.
    /// Otherwise, on failure or exception, <see cref="DbContext.ChangeTracker"/> is cleared to discard stale state.
    /// If the provider does not support savepoints, a nested failure or exception cannot be undone on its own, so the
    /// outermost call rolls back the whole transaction and throws <see cref="InvalidOperationException"/>, which the
    /// pipeline returns as <c>InternalError</c>. A parent that returns the nested failure is unaffected; one that
    /// carries on after it needs a provider that supports savepoints.
    /// </remarks>
    public async Task<TResultWrapper> ExecuteInTransactionAsync<TResultWrapper>(
        Func<CancellationToken, Task<TResultWrapper>> operation,
        CancellationToken cancellationToken = default)
        where TResultWrapper : IResult
    {
        if (context.Database.CurrentTransaction is { } currentTransaction)
        {
            return await ExecuteInSavepointAsync(currentTransaction, operation, cancellationToken);
        }

        IExecutionStrategy strategy = context.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(
            state: (context, operation),
            operation: async (dbContext, state, innerCancellationToken) =>
            {
                _transactionDoomed = false;

                await using IDbContextTransaction transaction =
                    await dbContext.Database.BeginTransactionAsync(innerCancellationToken);

                try
                {
                    TResultWrapper result = await state.operation(innerCancellationToken);

                    if (result.IsSuccess && !_transactionDoomed)
                    {
                        await transaction.CommitAsync(innerCancellationToken);

                        return result;
                    }

                    await transaction.RollbackAsync(innerCancellationToken);
                    state.context.ChangeTracker.Clear();

                    if (result.IsSuccess)
                    {
                        throw new InvalidOperationException(
                            "A nested transacted command failed, and the database provider does not support savepoints, "
                            + "so its changes could not be undone on their own. The whole transaction was rolled back. "
                            + "Return the child's failure (for example with MapFailure) rather than carrying on, or use "
                            + "a provider or connection that supports savepoints (for SQL Server, turn off "
                            + "MultipleActiveResultSets).");
                    }

                    return result;
                }
                catch
                {
                    state.context.ChangeTracker.Clear();
                    throw;
                }
            },
            verifySucceeded: null,
            cancellationToken);
    }

    private async Task<TResultWrapper> ExecuteInSavepointAsync<TResultWrapper>(
        IDbContextTransaction transaction,
        Func<CancellationToken, Task<TResultWrapper>> operation,
        CancellationToken cancellationToken)
        where TResultWrapper : IResult
    {
        if (!transaction.SupportsSavepoints)
        {
            try
            {
                TResultWrapper nestedResult = await operation(cancellationToken);
                _transactionDoomed |= nestedResult.IsFailure;

                return nestedResult;
            }
            catch
            {
                _transactionDoomed = true;
                throw;
            }
        }

        // Unique per unit: SQL Server cannot release a savepoint, so a reused name could roll back to a stale one.
        string savepoint = $"DannyGoodacre_Cqrs_{++_savepointCount}";

        List<EntrySnapshot> snapshot = context.ChangeTracker.Entries().Select(EntrySnapshot.Take).ToList();

        await transaction.CreateSavepointAsync(savepoint, cancellationToken);

        TResultWrapper result;

        try
        {
            result = await operation(cancellationToken);
        }
        catch
        {
            await transaction.RollbackToSavepointAsync(savepoint, CancellationToken.None);
            RestoreChangeTracker(snapshot);
            throw;
        }

        if (result.IsSuccess)
        {
            await transaction.ReleaseSavepointAsync(savepoint, cancellationToken);
        }
        else
        {
            await transaction.RollbackToSavepointAsync(savepoint, cancellationToken);
            RestoreChangeTracker(snapshot);
        }

        return result;
    }

    private void RestoreChangeTracker(List<EntrySnapshot> snapshot)
    {
        HashSet<object> before = snapshot.Select(s => s.Entry.Entity).ToHashSet(ReferenceEqualityComparer.Instance);

        foreach (EntityEntry entry in context.ChangeTracker.Entries().Where(e => !before.Contains(e.Entity)).ToList())
        {
            entry.State = EntityState.Detached;
        }

        foreach (EntrySnapshot entry in snapshot)
        {
            entry.Restore();
        }
    }

    private sealed record EntrySnapshot(
        EntityEntry Entry,
        EntityState State,
        PropertyValues OriginalValues,
        PropertyValues CurrentValues,
        IReadOnlyList<PropertyEntry> TemporaryProperties)
    {
        public static EntrySnapshot Take(EntityEntry entry) => new(
            entry,
            entry.State,
            entry.OriginalValues.Clone(),
            entry.CurrentValues.Clone(),
            entry.Properties.Where(p => p.IsTemporary).ToList());

        public void Restore()
        {
            if (State == EntityState.Added)
            {
                // A save inside the savepoint may have given the entity a real key, which a tracked entry cannot change.
                Entry.State = EntityState.Detached;
                Entry.CurrentValues.SetValues(CurrentValues);

                foreach (PropertyEntry property in TemporaryProperties)
                {
                    property.CurrentValue = property.Metadata.Sentinel;
                }

                Entry.State = EntityState.Added;

                return;
            }

            if (Entry.State == EntityState.Detached)
            {
                Entry.State = EntityState.Unchanged;
            }

            Entry.OriginalValues.SetValues(OriginalValues);
            Entry.CurrentValues.SetValues(CurrentValues);

            if (Entry.State != State)
            {
                Entry.State = State;
            }
        }
    }
}
