namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Decision of the application for an unresolved import.</summary>
[PublicAPI]
public sealed record ImportResolution
{
    /// <summary>Gets the outcome.</summary>
    public required ImportResolutionOutcome Outcome { get; init; }

    /// <summary>Gets the reason; required, at most 1000 characters.</summary>
    public required string Reason { get; init; }
}
