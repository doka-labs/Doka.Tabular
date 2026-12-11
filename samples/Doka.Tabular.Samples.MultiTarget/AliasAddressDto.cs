namespace Doka.Tabular.Samples.MultiTarget;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record AliasAddressDto(
    int TenantId,
    string ExternalId,
    string City
);
