namespace Doka.Tabular.Samples.MinimalApi;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record ErrorResponse(
    string Code,
    long? Row,
    int? Column,
    string? Property
);
