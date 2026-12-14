namespace DannyGoodacre.Cqrs;

/// <summary>
/// Marker interface indicating that a command mutates state and requires automatic unit of work persistence.
/// </summary>
public interface IStateCommand : ICommand;

/// <summary>
/// Marker interface indicating that a command mutates state, requires automatic unit of work persistence, and returns
/// a value of type <typeparamref name="TResult"/> on success.
/// </summary>
/// <typeparam name="TResult">The type of value the command returns.</typeparam>
public interface IStateCommand<TResult> : IStateCommand, ICommand<TResult> where TResult : notnull;
