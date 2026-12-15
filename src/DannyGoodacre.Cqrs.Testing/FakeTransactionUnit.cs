using DannyGoodacre.Results;

namespace DannyGoodacre.Cqrs.Testing;

/// <summary>
/// A database-free <see cref="ITransactionUnit"/> for testing handlers whose data access is mocked.
/// It runs each operation directly and counts saves, commits, and rollbacks.
/// </summary>
/// <remarks>
/// Register it with <see cref="CqrsTestingServiceCollectionExtensions.AddFakeTransactionUnit"/>. To read the counters
/// of the instance that a request used, register your own instance as a singleton after that call; the
/// <see cref="IStateUnit"/> and <see cref="ITransactionUnit"/> registrations then resolve to it.
/// </remarks>
public sealed class FakeTransactionUnit : ITransactionUnit
{
    /// <summary>
    /// Gets the number of calls to <see cref="SaveChangesAsync"/> that completed without throwing.
    /// </summary>
    public int SaveChangesCount { get; private set; }

    /// <summary>
    /// Gets the number of transactions that <see cref="ExecuteInTransactionAsync{TResultWrapper}"/> started.
    /// Calls that joined an open transaction are not counted.
    /// </summary>
    public int TransactionsStarted { get; private set; }

    /// <summary>
    /// Gets the number of transactions committed because the operation returned a success result.
    /// </summary>
    public int TransactionsCommitted { get; private set; }

    /// <summary>
    /// Gets the number of transactions rolled back because the operation returned a failure result or threw.
    /// </summary>
    public int TransactionsRolledBack { get; private set; }

    /// <summary>
    /// Gets or sets whether a transaction is open on this unit.
    /// </summary>
    /// <remarks>
    /// Set it to <see langword="true"/> to simulate a transaction that the pipeline did not start: calls to
    /// <see cref="ExecuteInTransactionAsync{TResultWrapper}"/> then join it, and nothing is counted as started,
    /// committed, or rolled back.
    /// </remarks>
    public bool HasActiveTransaction { get; set; }

    /// <summary>
    /// Gets or sets the exception that <see cref="SaveChangesAsync"/> throws. When <see langword="null"/>, saving
    /// succeeds.
    /// </summary>
    public Exception? SaveChangesException { get; set; }

    /// <summary>
    /// Counts a save, or throws <see cref="SaveChangesException"/> when it is set.
    /// </summary>
    /// <param name="cancellationToken">Not used.</param>
    /// <returns>A task whose result is always <c>0</c>, because nothing is written.</returns>
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (SaveChangesException is not null)
        {
            return Task.FromException<int>(SaveChangesException);
        }

        SaveChangesCount++;

        return Task.FromResult(0);
    }

    /// <summary>
    /// Runs <paramref name="operation"/>, joining the open transaction if there is one, or otherwise starting one
    /// that commits on a success result and rolls back on a failure result or an exception, which is rethrown.
    /// </summary>
    /// <typeparam name="TResultWrapper">The type of <see cref="IResult"/> returned by the operation.</typeparam>
    /// <param name="operation">The operation to run.</param>
    /// <param name="cancellationToken">The token passed to <paramref name="operation"/>.</param>
    /// <returns>The result of <paramref name="operation"/>.</returns>
    public async Task<TResultWrapper> ExecuteInTransactionAsync<TResultWrapper>(
        Func<CancellationToken, Task<TResultWrapper>> operation,
        CancellationToken cancellationToken = default)
        where TResultWrapper : IResult
    {
        if (HasActiveTransaction)
        {
            return await operation(cancellationToken).ConfigureAwait(false);
        }

        HasActiveTransaction = true;
        TransactionsStarted++;

        try
        {
            TResultWrapper result = await operation(cancellationToken).ConfigureAwait(false);

            if (result.IsSuccess)
            {
                TransactionsCommitted++;
            }
            else
            {
                TransactionsRolledBack++;
            }

            return result;
        }
        catch
        {
            TransactionsRolledBack++;
            throw;
        }
        finally
        {
            HasActiveTransaction = false;
        }
    }
}
