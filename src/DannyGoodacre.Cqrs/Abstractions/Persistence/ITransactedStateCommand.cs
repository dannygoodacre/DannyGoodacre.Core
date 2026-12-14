namespace DannyGoodacre.Cqrs;

/// <summary>
/// Marker interface indicating that a command mutates state within an explicit database transaction boundary.
/// </summary>
public interface ITransactedStateCommand : ICommand;

/// <summary>
/// Marker interface indicating that a command mutates state within an explicit database transaction boundary and
/// returns a value of type <typeparamref name="TResult"/> on success.
/// </summary>
/// <typeparam name="TResult">The type of value the command returns.</typeparam>
public interface ITransactedStateCommand<TResult> : ITransactedStateCommand, ICommand<TResult> where TResult : notnull;
