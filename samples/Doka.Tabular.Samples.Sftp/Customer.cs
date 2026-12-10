namespace Doka.Tabular.Samples.Sftp;

/// <summary>A customer of the agreed file layout without header.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record Customer(
    int Number,
    string Name,
    string City
);
