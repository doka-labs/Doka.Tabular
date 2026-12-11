namespace Doka.Tabular.Samples.EntityFrameworkCore;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record UserDto(
    int PersonnelNumber,
    string Email,
    string Name
);
