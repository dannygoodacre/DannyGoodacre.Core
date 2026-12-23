using System.Collections.Concurrent;
using System.Reflection;
using DannyGoodacre.Results;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Testing;

namespace DannyGoodacre.Cqrs.Testing;

/// <summary>
/// Builds a service provider from your registrations and sends commands and queries through the real pipeline,
/// each in its own scope.
/// </summary>
public sealed class CqrsTestHost : IAsyncDisposable
{
    private const BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;

    private static readonly ConcurrentDictionary<Type, Func<IServiceProvider, ICommand, CancellationToken, Task<IResult>>> CommandDispatchers = new();

    private readonly ServiceProvider _provider;

    private CqrsTestHost(ServiceProvider provider)
    {
        _provider = provider;
        LogCollector = provider.GetFakeLogCollector();
    }

    /// <summary>
    /// Gets the collector of every log record that the pipeline and your services write.
    /// </summary>
    public FakeLogCollector LogCollector { get; }

    /// <summary>
    /// Creates a host. Fake logging is added first, then <paramref name="configureServices"/> runs, and the provider
    /// is built with scope and build validation.
    /// </summary>
    /// <param name="configureServices">
    /// Registers the services under test, for example with <c>AddCqrsHandlers</c>, persistence units such as
    /// <see cref="CqrsTestingServiceCollectionExtensions.AddFakeTransactionUnit"/>, and fakes.
    /// </param>
    /// <returns>The new host.</returns>
    /// <exception cref="AggregateException">
    /// A registered service, such as a handler, cannot be created because a dependency is not registered. Missing persistence
    /// units and dependencies of open generic validators are not detected here; the first request that needs them throws.
    /// </exception>
    public static CqrsTestHost Create(Action<IServiceCollection> configureServices)
    {
        var services = new ServiceCollection();

        services.AddFakeLogging();

        configureServices(services);

        return new CqrsTestHost(services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true,
        }));
    }

    /// <summary>
    /// Sends a command without a return value through the pipeline in a new scope, using the
    /// <see cref="ICommandHandler{TCommand}"/> for its runtime type.
    /// </summary>
    /// <param name="command">The command to send.</param>
    /// <param name="cancellationToken">A token passed to the pipeline.</param>
    /// <returns>The result of the pipeline.</returns>
    /// <exception cref="InvalidOperationException">No handler is registered for the command type, or a dependency of its pipeline is not registered.</exception>
    public async Task<IResult> SendAsync(ICommand command, CancellationToken cancellationToken = default)
    {
        Func<IServiceProvider, ICommand, CancellationToken, Task<IResult>> dispatch = CommandDispatchers.GetOrAdd(
            command.GetType(),
            static type => CreateDispatcher<Func<IServiceProvider, ICommand, CancellationToken, Task<IResult>>>(nameof(HandleCommandAsync), type));

        AsyncServiceScope scope = _provider.CreateAsyncScope();
        await using var _ = scope.ConfigureAwait(false);

        return await dispatch(scope.ServiceProvider, command, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Sends a command with a return value through the pipeline in a new scope, using the
    /// <see cref="ICommandHandler{TCommand, TResult}"/> for its runtime type.
    /// </summary>
    /// <typeparam name="TResult">The type of value the command returns.</typeparam>
    /// <param name="command">The command to send.</param>
    /// <param name="cancellationToken">A token passed to the pipeline.</param>
    /// <returns>The result of the pipeline.</returns>
    /// <exception cref="InvalidOperationException">No handler is registered for the command type, or a dependency of its pipeline is not registered.</exception>
    public async Task<IResult<TResult>> SendAsync<TResult>(ICommand<TResult> command, CancellationToken cancellationToken = default)
        where TResult : notnull
    {
        Func<IServiceProvider, ICommand<TResult>, CancellationToken, Task<IResult<TResult>>> dispatch = Dispatchers<TResult>.Commands.GetOrAdd(
            command.GetType(),
            static type => CreateDispatcher<Func<IServiceProvider, ICommand<TResult>, CancellationToken, Task<IResult<TResult>>>>(nameof(HandleCommandAsync), type, typeof(TResult)));

        AsyncServiceScope scope = _provider.CreateAsyncScope();
        await using var _ = scope.ConfigureAwait(false);

        return await dispatch(scope.ServiceProvider, command, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Sends a query through the pipeline in a new scope, using the <see cref="IQueryHandler{TQuery, TResult}"/> for
    /// its runtime type.
    /// </summary>
    /// <typeparam name="TResult">The type of data the query returns.</typeparam>
    /// <param name="query">The query to send.</param>
    /// <param name="cancellationToken">A token passed to the pipeline.</param>
    /// <returns>The result of the pipeline.</returns>
    /// <exception cref="InvalidOperationException">No handler is registered for the query type, or a dependency of its pipeline is not registered.</exception>
    public async Task<IResult<TResult>> QueryAsync<TResult>(IQuery<TResult> query, CancellationToken cancellationToken = default)
        where TResult : notnull
    {
        Func<IServiceProvider, IQuery<TResult>, CancellationToken, Task<IResult<TResult>>> dispatch = Dispatchers<TResult>.Queries.GetOrAdd(
            query.GetType(),
            static type => CreateDispatcher<Func<IServiceProvider, IQuery<TResult>, CancellationToken, Task<IResult<TResult>>>>(nameof(HandleQueryAsync), type, typeof(TResult)));

        AsyncServiceScope scope = _provider.CreateAsyncScope();
        await using var _ = scope.ConfigureAwait(false);

        return await dispatch(scope.ServiceProvider, query, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a scope for arranging or inspecting state outside a request.
    /// </summary>
    /// <returns>A new scope, which the caller disposes.</returns>
    public AsyncServiceScope CreateScope() => _provider.CreateAsyncScope();

    /// <summary>
    /// Disposes the service provider and every service it created.
    /// </summary>
    /// <returns>A task that completes when the provider is disposed.</returns>
    public ValueTask DisposeAsync() => _provider.DisposeAsync();

    private static TDelegate CreateDispatcher<TDelegate>(string methodName, params Type[] typeArguments)
        where TDelegate : Delegate
        => typeof(CqrsTestHost)
            .GetMethods(PrivateStatic)
            .Single(m => m.Name == methodName && m.GetGenericArguments().Length == typeArguments.Length)
            .MakeGenericMethod(typeArguments)
            .CreateDelegate<TDelegate>();

    private static Task<IResult> HandleCommandAsync<TCommand>(IServiceProvider services, ICommand command, CancellationToken cancellationToken)
        where TCommand : ICommand
        => GetHandler<ICommandHandler<TCommand>>(services, typeof(TCommand)).HandleAsync((TCommand)command, cancellationToken);

    private static Task<IResult<TResult>> HandleCommandAsync<TCommand, TResult>(IServiceProvider services, ICommand<TResult> command, CancellationToken cancellationToken)
        where TCommand : ICommand<TResult>
        where TResult : notnull
        => GetHandler<ICommandHandler<TCommand, TResult>>(services, typeof(TCommand)).HandleAsync((TCommand)command, cancellationToken);

    private static Task<IResult<TResult>> HandleQueryAsync<TQuery, TResult>(IServiceProvider services, IQuery<TResult> query, CancellationToken cancellationToken)
        where TQuery : IQuery<TResult>
        where TResult : notnull
        => GetHandler<IQueryHandler<TQuery, TResult>>(services, typeof(TQuery)).HandleAsync((TQuery)query, cancellationToken);

    private static THandler GetHandler<THandler>(IServiceProvider services, Type requestType)
        where THandler : notnull
        => services.GetService<THandler>()
           ?? throw new InvalidOperationException(
               $"No handler is registered for '{requestType.FullName}'. Register it with AddCqrsHandlers in the configureServices callback of CqrsTestHost.Create.");

    private static class Dispatchers<TResult>
        where TResult : notnull
    {
        public static readonly ConcurrentDictionary<Type, Func<IServiceProvider, ICommand<TResult>, CancellationToken, Task<IResult<TResult>>>> Commands = new();

        public static readonly ConcurrentDictionary<Type, Func<IServiceProvider, IQuery<TResult>, CancellationToken, Task<IResult<TResult>>>> Queries = new();
    }
}
