namespace Doka.Tabular.Samples.EntityFrameworkCore;

public sealed class User
{
    private User() { }

    // WHY: EF Core assigns the generated key when it saves or reads the entity and reads it to track the entity.
    [UsedImplicitly]
    public long Id { get; private init; }

    public int PersonnelNumber { get; private init; }

    public string Email { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public static User Create(
        int personnelNumber,
        string email,
        string name
    )
    {
        if (personnelNumber <= 0)
        {
            throw new InvalidUserException("The personnel number must be positive.");
        }

        return new User { PersonnelNumber = personnelNumber }.Change(email, name);
    }

    public User Change(
        string email,
        string name
    )
    {
        if (name.Length is 0 or > 80)
        {
            throw new InvalidUserException("The name has 1 to 80 characters.");
        }

        Email = email;
        Name = name;

        return this;
    }
}
