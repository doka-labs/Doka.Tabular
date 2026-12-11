namespace Doka.Tabular.Samples.MinimalApi;

/// <summary>An exported contact; <see cref="FullName" /> exists only for the export.</summary>
public sealed record Contact(
    int Number,
    string Email,
    string FirstName,
    string LastName,
    DateOnly Since
)
{
    public string FullName => $"{FirstName} {LastName}";
}
