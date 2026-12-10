namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Status of a standalone journal call.</summary>
[PublicAPI]
public enum JournalCallStatus
{
    /// <summary>The call completed.</summary>
    Succeeded = 0,

    /// <summary>The entry does not exist in this journal.</summary>
    NotFound = 1,

    /// <summary>The state contradicts the request, for example evidence of a commit against <see cref="ImportResolutionOutcome.NoChanges" />.</summary>
    Conflict = 2,

    /// <summary>The call failed technically; <see cref="TabularJournalResult.Error" /> names the cause.</summary>
    Failed = 3,

    /// <summary>The call was canceled.</summary>
    Canceled = 4,
}
