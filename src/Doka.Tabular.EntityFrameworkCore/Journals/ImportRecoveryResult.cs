namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Result of <c>RecoverImportAsync</c>: the call status separate from the import state.</summary>
[PublicAPI]
public sealed class ImportRecoveryResult : TabularJournalResult
{
    internal ImportRecoveryResult(
        JournalCallStatus status,
        ImportRecoveryState? state,
        TabularError? error
    ) : base(status, error)
    {
        State = state;
    }

    /// <summary>Gets the state; <see langword="null" /> when the call did not succeed.</summary>
    public ImportRecoveryState? State { get; }
}
