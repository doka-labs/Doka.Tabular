namespace Doka.Tabular.Benchmarks;

/// <summary>Values whose text depends on culture, style, offset, unit, or label.</summary>
public sealed record ConversionRow(
    int Id,
    decimal Amount,
    decimal Share,
    DateTimeOffset At,
    TimeSpan Duration,
    Rights Rights,
    bool Approved,
    DateOnly Day
);
