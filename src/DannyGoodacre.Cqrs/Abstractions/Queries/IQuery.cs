namespace DannyGoodacre.Cqrs;

/// <summary>
/// Defines a query request.
/// </summary>
public interface IQuery<TResult> : IRequest where TResult : notnull;
