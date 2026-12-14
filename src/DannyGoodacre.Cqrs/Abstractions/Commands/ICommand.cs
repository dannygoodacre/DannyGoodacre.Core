namespace DannyGoodacre.Cqrs;

/// <summary>
/// Defines a command request.
/// </summary>
public interface ICommand : IRequest;

/// <summary>
/// Defines a command request that returns a value of type <typeparamref name="TResult"/> on success.
/// </summary>
/// <typeparam name="TResult">The type of value the command returns.</typeparam>
public interface ICommand<TResult> : ICommand where TResult : notnull;
