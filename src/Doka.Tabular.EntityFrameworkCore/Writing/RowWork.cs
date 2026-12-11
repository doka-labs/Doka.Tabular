namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>
/// One validated row prepared for the targets: the records per bound target, the location for errors, and the source
/// coordinates listed when a target rejects it.
/// </summary>
internal sealed record RowWork(
    int Index,
    IReadOnlyList<object> Records,
    TabularErrorLocation Location,
    TabularRejectedRecord Source
);
