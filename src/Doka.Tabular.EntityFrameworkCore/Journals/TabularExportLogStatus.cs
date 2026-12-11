namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Status of a stored export.</summary>
[PublicAPI]
public enum TabularExportLogStatus
{
    /// <summary>The file is being produced.</summary>
    Generating = 0,

    /// <summary>The file is being stored.</summary>
    Storing = 1,

    /// <summary>The file is stored and can be downloaded until <see cref="TabularExportLog.ExpiresAt" />.</summary>
    Ready = 2,

    /// <summary>The export failed.</summary>
    Failed = 3,

    /// <summary>The export was canceled.</summary>
    Canceled = 4,

    /// <summary>The stored file was deleted.</summary>
    Deleted = 5,
}
