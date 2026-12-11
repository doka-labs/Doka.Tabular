namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Settings of the standalone journal calls (recover, resolve, delete); imports and exports use their own settings.</summary>
[PublicAPI]
public sealed record TabularJournalOptions
{
    /// <summary>Gets the logging and tracing settings; the default logs nothing.</summary>
    public TabularDiagnosticsOptions Diagnostics { get; init; } = new();

    /// <summary>Gets the clock of the standalone calls; the default is <see cref="TimeProvider.System" />.</summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;
}
