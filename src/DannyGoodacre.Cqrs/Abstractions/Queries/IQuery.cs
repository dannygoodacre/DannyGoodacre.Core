namespace DannyGoodacre.Cqrs;

/// <summary>
/// Defines a read-only request that returns a value.
/// </summary>
/// <typeparam name="TResult">The type of the value that the query returns.</typeparam>
public interface IQuery<TResult> : IRequest where TResult : notnull;
