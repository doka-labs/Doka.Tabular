namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>State of an import determined by <c>RecoverImportAsync</c>.</summary>
[PublicAPI]
public enum ImportRecoveryState
{
    /// <summary>The attempt ended without changes; a new attempt is possible.</summary>
    NoChanges = 0,

    /// <summary>Data was committed; the file counts as imported.</summary>
    Imported = 1,

    /// <summary>The attempt is still running in this process.</summary>
    InProgress = 2,

    /// <summary>The evidence does not decide the state; the application resolves it with <c>ResolveImportAsync</c>.</summary>
    Unresolved = 3,
}
