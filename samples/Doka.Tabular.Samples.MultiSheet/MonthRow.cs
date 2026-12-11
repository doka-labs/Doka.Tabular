namespace Doka.Tabular.Samples.MultiSheet;

public sealed record MonthRow(
    DateOnly Month,
    decimal Income,
    decimal Expenses
);
