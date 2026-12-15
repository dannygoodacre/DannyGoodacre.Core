using DannyGoodacre.Results;
using Microsoft.Extensions.Logging;

namespace DannyGoodacre.Cqrs;

internal sealed class CommandLoggingDecorator<TCommand>(
    ICommandHandler<TCommand> inner,
    ILogger<TCommand> logger,
    PostCommitScope postCommitScope)
    : LoggingDecoratorBase<TCommand>(logger), ICommandHandler<TCommand>
    where TCommand : ICommand
{
    public async Task<IResult> HandleAsync(TCommand command, CancellationToken cancellationToken = default)
    {
        var result = await ExecuteWithLoggingAsync(ct => inner.HandleAsync(command, ct), cancellationToken).ConfigureAwait(false);

        // The outermost decorator of every command, so it sees every child failure, validation included.
        if (result.IsFailure)
        {
            postCommitScope.Doom();
        }

        return result;
    }
}

internal sealed class CommandLoggingDecorator<TCommand, TResponse>(
    ICommandHandler<TCommand, TResponse> inner,
    ILogger<TCommand> logger,
    PostCommitScope postCommitScope)
    : LoggingDecoratorBase<TCommand, TResponse>(logger), ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
    where TResponse : notnull
{
    public async Task<IResult<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken = default)
    {
        var result = await ExecuteWithLoggingAsync(ct => inner.HandleAsync(command, ct), cancellationToken).ConfigureAwait(false);

        // The outermost decorator of every command, so it sees every child failure, validation included.
        if (result.IsFailure)
        {
            postCommitScope.Doom();
        }

        return result;
    }
}
