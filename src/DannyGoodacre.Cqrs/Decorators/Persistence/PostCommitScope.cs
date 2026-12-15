namespace DannyGoodacre.Cqrs;

/// <summary>
/// Tracks the transaction of the outermost transacted command: the post-commit hooks of child commands, held until
/// it commits, and whether a child command failed, which makes the whole transaction fail.
/// One instance exists for each service scope.
/// </summary>
internal sealed class PostCommitScope
{
    public const string DoomedMessage =
        "A nested command failed, so the whole transaction was rolled back. "
        + "Return the child's failure, for example with MapFailure, rather than carrying on.";

    private List<Func<Task>>? _deferredHooks;

    /// <summary>
    /// Indicates whether a transacted command is running in this scope.
    /// </summary>
    public bool IsInTransaction => _deferredHooks is not null;

    /// <summary>
    /// Indicates whether a command failed or threw inside the current transaction attempt.
    /// </summary>
    public bool IsDoomed { get; private set; }

    /// <summary>
    /// Starts a transaction attempt with an empty list. An execution strategy retry calls this again.
    /// </summary>
    public void Begin()
    {
        _deferredHooks = [];
        IsDoomed = false;
    }

    /// <summary>
    /// Adds hooks to run after the outermost commit.
    /// </summary>
    public void Defer(Func<Task> runHooks) => _deferredHooks?.Add(runHooks);

    /// <summary>
    /// Ends the transaction and returns the deferred hooks. Run them only if the transaction committed.
    /// </summary>
    public IReadOnlyList<Func<Task>> End()
    {
        IReadOnlyList<Func<Task>> deferredHooks = _deferredHooks ?? [];

        _deferredHooks = null;
        IsDoomed = false;

        return deferredHooks;
    }

    /// <summary>
    /// Marks the transaction in progress, if any, as failed, so the outermost transacted command rolls it back.
    /// </summary>
    public void Doom() => IsDoomed |= IsInTransaction;
}
