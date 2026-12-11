namespace Doka.Tabular;

/// <summary>
/// What an export produces and whom it tells: the format, the content type, and the progress of the call. A struct, so
/// that a call without progress allocates nothing for it.
/// </summary>
/// <param name="FormatName">The format name of the export log.</param>
/// <param name="ContentType">The content type of the produced file.</param>
/// <param name="Progress">The progress of the call, told the end of the export; may be null.</param>
internal readonly record struct ExportOutput(
    string FormatName,
    string ContentType,
    ProgressReporter? Progress
);
