namespace Doka.Tabular;

internal sealed record TimeRounding(
    TimeSpan Step,
    MidpointRounding Mode
);
