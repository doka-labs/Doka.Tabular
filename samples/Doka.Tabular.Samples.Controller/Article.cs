namespace Doka.Tabular.Samples.Controller;

/// <summary>An article; the stock may be zero but not negative.</summary>
public sealed record Article(
    string Number,
    int Stock
);
