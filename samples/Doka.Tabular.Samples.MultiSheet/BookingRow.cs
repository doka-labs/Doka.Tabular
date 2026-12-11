namespace Doka.Tabular.Samples.MultiSheet;

public sealed record BookingRow(
    DateOnly Date,
    string Category,
    decimal? Amount,
    DateTime CreatedAt
);
