using DannyGoodacre.Results;

namespace DannyGoodacre.Cqrs;

/// <summary>
/// Defines a side effect that runs after the pipeline commits the changes of a void state command.
/// </summary>
/// <remarks>
/// Inside a transaction that the pipeline did not start, the hook runs before that transaction commits,
/// and still runs if it rolls back.
/// </remarks>
/// <typeparam name="TCommand">The type of command that was executed.</typeparam>
public interface IPostCommitHook<TCommand>
    where TCommand : ICommand
{
    /// <summary>
    /// Executes side effects after the pipeline commits the changes of the command.
    /// </summary>
    /// <param name="command">The command that was executed.</param>
    /// <param name="result">The outcome returned by the command handler.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    Task AfterCommitAsync(TCommand command, IResult result, CancellationToken cancellationToken = default);
}

/// <summary>
/// Defines a side effect that runs after the pipeline commits the changes of a value-returning state command.
/// </summary>
/// <remarks>
/// Inside a transaction that the pipeline did not start, the hook runs before that transaction commits,
/// and still runs if it rolls back.
/// </remarks>
/// <typeparam name="TCommand">The type of command that was executed.</typeparam>
/// <typeparam name="TResult">The return payload type produced by the command execution.</typeparam>
public interface IPostCommitHook<TCommand, TResult>
    where TCommand : ICommand<TResult>
    where TResult : notnull
{
    /// <summary>
    /// Executes side effects after the pipeline commits the changes of the command.
    /// </summary>
    /// <param name="command">The command that was executed.</param>
    /// <param name="result">The result payload returned by the command handler.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    Task AfterCommitAsync(TCommand command, IResult<TResult> result, CancellationToken cancellationToken = default);
}
