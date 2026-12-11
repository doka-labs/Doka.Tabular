namespace Doka.Tabular.Samples.NestedMaps;

public sealed record Order(
    string Number,
    Address Billing,
    Address? Shipping,
    Money Total,
    DateTimeOffset PlacedAt,
    OrderState State,
    Services Services,
    bool Paid
);
