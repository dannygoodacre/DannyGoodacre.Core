using DannyGoodacre.Results;
using Microsoft.Extensions.Logging;

namespace DannyGoodacre.Cqrs;

internal static partial class LoggerExtensions
{
    // Request lifecycle
    [LoggerMessage(EventId = (int)CqrsLogEvent.RequestStarted, EventName = nameof(CqrsLogEvent.RequestStarted), Level = LogLevel.Information, Message = "'{RequestName}' started")]
    public static partial void LogRequestStarted(this ILogger logger, string requestName);

    [LoggerMessage(EventId = (int)CqrsLogEvent.RequestSucceeded, EventName = nameof(CqrsLogEvent.RequestSucceeded), Level = LogLevel.Information, Message = "'{RequestName}' completed successfully in {ElapsedMilliseconds:0.0}ms")]
    public static partial void LogRequestSucceeded(this ILogger logger, string requestName, double elapsedMilliseconds);

    [LoggerMessage(EventId = (int)CqrsLogEvent.RequestCanceledPreExecution, EventName = nameof(CqrsLogEvent.RequestCanceledPreExecution), Level = LogLevel.Warning, Message = "'{RequestName}' canceled before handling")]
    public static partial void LogRequestCanceledPreExecution(this ILogger logger, string requestName);

    [LoggerMessage(EventId = (int)CqrsLogEvent.RequestFailed, EventName = nameof(CqrsLogEvent.RequestFailed), Level = LogLevel.Warning, Message = "'{RequestName}' failed after {ElapsedMilliseconds:0.0}ms: {Result}")]
    public static partial void LogRequestFailed(this ILogger logger, string requestName, double elapsedMilliseconds, IResult result);

    [LoggerMessage(EventId = (int)CqrsLogEvent.RequestCanceledMidExecution, EventName = nameof(CqrsLogEvent.RequestCanceledMidExecution), Level = LogLevel.Warning, Message = "'{RequestName}' canceled after {ElapsedMilliseconds:0.0}ms during handling")]
    public static partial void LogRequestCanceledMidExecution(this ILogger logger, string requestName, double elapsedMilliseconds);

    [LoggerMessage(EventId = (int)CqrsLogEvent.RequestFaulted, EventName = nameof(CqrsLogEvent.RequestFaulted), Level = LogLevel.Error, Message = "'{RequestName}' threw an exception after {ElapsedMilliseconds:0.0}ms")]
    public static partial void LogRequestFaulted(this ILogger logger, string requestName, double elapsedMilliseconds, Exception ex);

    [LoggerMessage(EventId = (int)CqrsLogEvent.RequestValidationFailed, EventName = nameof(CqrsLogEvent.RequestValidationFailed), Level = LogLevel.Warning, Message = "'{RequestName}' failed validation")]
    public static partial void LogRequestValidationFailed(this ILogger logger, string requestName);

    // Persistence
    [LoggerMessage(EventId = (int)CqrsLogEvent.SaveChangesCanceled, EventName = nameof(CqrsLogEvent.SaveChangesCanceled), Level = LogLevel.Warning, Message = "'{RequestName}' canceled while persisting changes")]
    public static partial void LogSaveChangesCanceled(this ILogger logger, string requestName);

    [LoggerMessage(EventId = (int)CqrsLogEvent.SaveChangesFaulted, EventName = nameof(CqrsLogEvent.SaveChangesFaulted), Level = LogLevel.Error, Message = "'{RequestName}' threw an unhandled exception while persisting changes")]
    public static partial void LogSaveChangesFaulted(this ILogger logger, string requestName, Exception ex);

    // Post-commit hooks
    [LoggerMessage(EventId = (int)CqrsLogEvent.PostCommitHookCanceledMidExecution, EventName = nameof(CqrsLogEvent.PostCommitHookCanceledMidExecution), Level = LogLevel.Warning, Message = "'{RequestName}' post-commit hook '{HookName}' canceled")]
    public static partial void LogPostCommitHookCanceledMidExecution(this ILogger logger, string requestName, string hookName);

    [LoggerMessage(EventId = (int)CqrsLogEvent.PostCommitHookFaulted, EventName = nameof(CqrsLogEvent.PostCommitHookFaulted), Level = LogLevel.Error, Message = "'{RequestName}' post-commit hook '{HookName}' threw an exception")]
    public static partial void LogPostCommitHookFaulted(this ILogger logger, string requestName, string hookName, Exception ex);

    [LoggerMessage(EventId = (int)CqrsLogEvent.PostCommitHookInUnmanagedTransaction, EventName = nameof(CqrsLogEvent.PostCommitHookInUnmanagedTransaction), Level = LogLevel.Warning, Message = "'{RequestName}' ran post-commit hooks inside a transaction that the pipeline did not start. It runs post-commit hooks before that transaction commits")]
    public static partial void LogPostCommitHookInUnmanagedTransaction(this ILogger logger, string requestName);

    // Transactions
    [LoggerMessage(EventId = (int)CqrsLogEvent.TransactionCanceled, EventName = nameof(CqrsLogEvent.TransactionCanceled), Level = LogLevel.Warning, Message = "'{RequestName}' canceled during transaction")]
    public static partial void LogTransactionCanceled(this ILogger logger, string requestName);

    [LoggerMessage(EventId = (int)CqrsLogEvent.TransactionFaulted, EventName = nameof(CqrsLogEvent.TransactionFaulted), Level = LogLevel.Error, Message = "'{RequestName}' threw an exception during transaction")]
    public static partial void LogTransactionFaulted(this ILogger logger, string requestName, Exception ex);
}
