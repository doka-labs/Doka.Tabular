namespace Doka.Tabular.Samples.MultiTarget;

public sealed class Address
{
    private Address() { }

    // WHY: EF Core assigns the generated key when it saves or reads the entity and reads it to track the entity.
    [UsedImplicitly]
    public long Id { get; private init; }

    public long UserId { get; private init; }

    public string City { get; private set; } = string.Empty;

    public static Address Create(
        long userId,
        string city
    ) => city.Length is 0 or > 60
        ? throw new InvalidAddressException("The city has 1 to 60 characters.")
        : new Address
        {
            UserId = userId,
            City = city,
        };

    public void Move(
        string city
    ) => City = city;
}
