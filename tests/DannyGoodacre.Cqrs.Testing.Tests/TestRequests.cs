using Microsoft.Extensions.DependencyInjection;

namespace DannyGoodacre.Cqrs.Testing.Tests;

public sealed record VoidCommand(string Name) : ICommand;

public sealed record ValueCommand(string Name) : ICommand<int>;

public sealed record EchoQuery(string Name) : IQuery<string>;

public sealed record ProbeQuery : IQuery<ScopedProbe>;

public sealed record UnhandledCommand : ICommand;

public sealed record UnhandledValueCommand : ICommand<int>;

public sealed record UnhandledQuery : IQuery<int>;

public enum Outcome
{
    Succeed,
    Fail,
    Throw,
    Nested,
}

public sealed record TransactedCommand(Outcome Outcome) : ITransactedStateCommand;

public sealed record InnerTransactedCommand : ITransactedStateCommand;

public sealed record StateCommand : IStateCommand;

public sealed class ScopedProbe;

public sealed class DisposableProbe : IDisposable
{
    public bool IsDisposed { get; private set; }

    public void Dispose() => IsDisposed = true;
}

public sealed class HookLog
{
    public List<(bool HasActiveTransaction, int TransactionsCommitted)> Runs { get; } = [];
}

internal static class Behaviour
{
    public static void Validate(string name, ValidationState validationState)
        => validationState.AddErrorIf(name.Length == 0, "Name", new ValidationError("Name is required.", "Required"));

    public static void ThrowIfRequested(string name)
    {
        if (name == "throw")
        {
            throw new InvalidOperationException("Handler failed.");
        }
    }
}

public sealed class VoidCommandHandler : ICommandHandler<VoidCommand>
{
    public Task<IResult> HandleAsync(VoidCommand command, CancellationToken cancellationToken = default)
    {
        Behaviour.ThrowIfRequested(command.Name);

        return Task.FromResult<IResult>(new Success());
    }
}

public sealed class VoidCommandValidator : IValidator<VoidCommand>
{
    public void Validate(VoidCommand request, ValidationState validationState) => Behaviour.Validate(request.Name, validationState);
}

public sealed class ValueCommandHandler : ICommandHandler<ValueCommand, int>
{
    public Task<IResult<int>> HandleAsync(ValueCommand command, CancellationToken cancellationToken = default)
    {
        Behaviour.ThrowIfRequested(command.Name);

        return Task.FromResult<IResult<int>>(new Success<int>(command.Name.Length));
    }
}

public sealed class ValueCommandValidator : IValidator<ValueCommand>
{
    public void Validate(ValueCommand request, ValidationState validationState) => Behaviour.Validate(request.Name, validationState);
}

public sealed class EchoQueryHandler : IQueryHandler<EchoQuery, string>
{
    public Task<IResult<string>> HandleAsync(EchoQuery query, CancellationToken cancellationToken = default)
    {
        Behaviour.ThrowIfRequested(query.Name);

        return Task.FromResult<IResult<string>>(new Success<string>(query.Name));
    }
}

public sealed class EchoQueryValidator : IValidator<EchoQuery>
{
    public void Validate(EchoQuery request, ValidationState validationState) => Behaviour.Validate(request.Name, validationState);
}

public sealed class ProbeQueryHandler(ScopedProbe probe) : IQueryHandler<ProbeQuery, ScopedProbe>
{
    public Task<IResult<ScopedProbe>> HandleAsync(ProbeQuery query, CancellationToken cancellationToken = default)
        => Task.FromResult<IResult<ScopedProbe>>(new Success<ScopedProbe>(probe));
}

public sealed class TransactedCommandHandler(ICommandHandler<InnerTransactedCommand> inner) : ICommandHandler<TransactedCommand>
{
    public async Task<IResult> HandleAsync(TransactedCommand command, CancellationToken cancellationToken = default)
        => command.Outcome switch
        {
            Outcome.Fail => new DomainError("Rejected."),
            Outcome.Throw => throw new InvalidOperationException("Handler failed."),
            Outcome.Nested => await inner.HandleAsync(new InnerTransactedCommand(), cancellationToken),
            _ => new Success(),
        };
}

public sealed class InnerTransactedCommandHandler : ICommandHandler<InnerTransactedCommand>
{
    public Task<IResult> HandleAsync(InnerTransactedCommand command, CancellationToken cancellationToken = default)
        => Task.FromResult<IResult>(new Success());
}

public sealed class TransactedCommandHook(FakeTransactionUnit unit, HookLog log) : IPostCommitHook<TransactedCommand>
{
    public Task AfterCommitAsync(TransactedCommand command, IResult result, CancellationToken cancellationToken = default)
    {
        log.Runs.Add((unit.HasActiveTransaction, unit.TransactionsCommitted));

        return Task.CompletedTask;
    }
}

public sealed class StateCommandHandler : ICommandHandler<StateCommand>
{
    public Task<IResult> HandleAsync(StateCommand command, CancellationToken cancellationToken = default)
        => Task.FromResult<IResult>(new Success());
}

internal static class TestHost
{
    public static CqrsTestHost Create(Action<IServiceCollection>? configureServices = null)
        => CqrsTestHost.Create(services =>
        {
            services
                .AddCqrsHandlers(typeof(TestHost).Assembly)
                .AddFakeTransactionUnit()
                .AddScoped<ScopedProbe>()
                .AddSingleton<HookLog>();

            configureServices?.Invoke(services);
        });
}
