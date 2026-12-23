using DannyGoodacre.Results;
using Microsoft.EntityFrameworkCore;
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
    /// <inheritdoc/>
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        => context.SaveChangesAsync(cancellationToken);

    /// <inheritdoc/>
    public bool HasActiveTransaction => context.Database.CurrentTransaction is not null;

    /// <inheritdoc/>
    /// <remarks>
    /// If a transaction is already open on the <see cref="DbContext"/>, the operation runs inside it, and this call
    /// does not commit, roll back, or clear the change tracker. That is left to whoever opened the transaction.
    /// Otherwise, this call starts a transaction inside the <see cref="IExecutionStrategy"/> configured on the
    /// <see cref="DbContext"/>. With a retrying strategy, a transient fault replays the whole operation.
    /// If the operation returns a failure or an exception is thrown in the transaction this call started,
    /// <see cref="DbContext.ChangeTracker"/> is cleared. That detaches every entity the <see cref="DbContext"/> tracks,
    /// including entities loaded or saved before this call.
    /// </remarks>
    public async Task<TResultWrapper> ExecuteInTransactionAsync<TResultWrapper>(
        Func<CancellationToken, Task<TResultWrapper>> operation,
        CancellationToken cancellationToken = default)
        where TResultWrapper : IResult
    {
        if (context.Database.CurrentTransaction is not null)
        {
            return await operation(cancellationToken).ConfigureAwait(false);
        }

        IExecutionStrategy strategy = context.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(
            state: (context, operation),
            operation: async (dbContext, state, innerCancellationToken) =>
            {
                IDbContextTransaction transaction =
                    await dbContext.Database.BeginTransactionAsync(innerCancellationToken).ConfigureAwait(false);
                await using var _ = transaction.ConfigureAwait(false);

                try
                {
                    TResultWrapper result = await state.operation(innerCancellationToken).ConfigureAwait(false);

                    if (result.IsSuccess)
                    {
                        await transaction.CommitAsync(innerCancellationToken).ConfigureAwait(false);
                    }
                    else
                    {
                        await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                        state.context.ChangeTracker.Clear();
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
            cancellationToken).ConfigureAwait(false);
    }
}
