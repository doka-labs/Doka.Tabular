namespace Doka.Tabular.Samples.MultiTarget;

public sealed class User
{
    private User() { }

    // WHY: EF Core assigns the generated key when it saves or reads the entity.
    [UsedImplicitly(ImplicitUseKindFlags.Assign)]
    public long Id { get; private init; }

    public int PersonnelNumber { get; private init; }

    public string Name { get; private set; } = string.Empty;

    public static User Create(
        int personnelNumber,
        string name
    ) => new()
    {
        PersonnelNumber = personnelNumber,
        Name = name,
    };

    public void Rename(
        string name
    ) => Name = name;
}
