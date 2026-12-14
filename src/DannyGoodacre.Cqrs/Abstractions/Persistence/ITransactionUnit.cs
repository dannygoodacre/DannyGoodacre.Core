using DannyGoodacre.Results;

namespace DannyGoodacre.Cqrs;

/// <summary>
/// Defines a contract extending <see cref="IStateUnit"/> to support explicit, atomic transaction management.
/// </summary>
public interface ITransactionUnit : IStateUnit
{
    /// <summary>
    /// Executes the specified asynchronous operation within an atomic transaction boundary.
    /// </summary>
    /// <typeparam name="TResultWrapper">The type of <see cref="IResult"/> returned by the operation.</typeparam>
    /// <param name="operation">The asynchronous operation delegate to execute inside the transaction.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests during transaction execution.</param>
    /// <returns>The <typeparamref name="TResultWrapper"/> produced by the operation.</returns>
    /// <remarks>
    /// Implementations are responsible for committing the transaction if the operation succeeds
    /// (<see cref="IResult.IsSuccess"/>), or rolling back if the operation returns a failure result or throws an exception.
    /// If a transaction is already open, the operation runs inside it: on success the outermost call commits, and on a
    /// failure result or an exception only the operation's own changes are undone, for example by rolling back to a
    /// savepoint, so the caller can continue. A store that cannot undo a nested operation on its own must instead roll
    /// back the whole transaction and make the outermost call fail.
    /// </remarks>
    Task<TResultWrapper> ExecuteInTransactionAsync<TResultWrapper>(
        Func<CancellationToken, Task<TResultWrapper>> operation,
        CancellationToken cancellationToken = default)
        where TResultWrapper : IResult;
}
