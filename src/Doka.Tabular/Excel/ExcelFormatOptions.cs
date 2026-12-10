namespace Doka.Tabular.Excel;

/// <summary>Settings of an <see cref="ExcelFormat" /> instance: infrastructure, limits, and call defaults.</summary>
[PublicAPI]
public sealed record ExcelFormatOptions
{
    /// <summary>Gets the logging settings.</summary>
    public TabularDiagnosticsOptions? Diagnostics { get; init; } = new();

    /// <summary>Gets the time provider; the default is <see cref="TimeProvider.System" />.</summary>
    public TimeProvider? TimeProvider { get; init; } = TimeProvider.System;

    /// <summary>Gets the in-memory size of the import buffer before spilling; the default is 16 MiB.</summary>
    public long ImportBufferBytes { get; init; } = ResourceLimits.DefaultBufferBytes;

    /// <summary>Gets the in-memory size of the output buffer before spilling; the default is 16 MiB.</summary>
    public long OutputBufferBytes { get; init; } = ResourceLimits.DefaultBufferBytes;

    /// <summary>Gets whether buffers may spill to temporary files; the default is <see langword="true" />.</summary>
    public bool AllowSpill { get; init; } = true;

    /// <summary>Gets the directory of temporary files; the default is the operating system's temporary directory.</summary>
    public string? TemporaryDirectory { get; init; }

    /// <summary>Gets the limit of simultaneously existing temporary bytes of a call; <see langword="null" /> means no limit.</summary>
    public long? MaxTemporaryBytes { get; init; }

    /// <summary>Gets the limit of bytes read from the input; <see langword="null" /> means no limit.</summary>
    public long? MaxInputBytes { get; init; }

    /// <summary>Gets the limit of UTF-16 code units of one cell text; <see langword="null" /> means no limit.</summary>
    public long? MaxFieldCharacters { get; init; }

    /// <summary>Gets the limit of actually expanded bytes of an import; the default is 1 GiB.</summary>
    public long? MaxExpandedBytes { get; init; } = ResourceLimits.DefaultMaxExpandedBytes;

    /// <summary>Gets the defaults of import calls.</summary>
    public ExcelImportOptions? Import { get; init; }

    /// <summary>Gets the defaults of export calls.</summary>
    public ExcelExportOptions? Export { get; init; }
}
