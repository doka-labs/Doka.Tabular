namespace Doka.Tabular;

/// <summary>A custom type bound through a built-in base type.</summary>
internal abstract class CustomConversion
{
    protected CustomConversion(
        FieldSettings baseSettings
    )
    {
        BaseSettings = baseSettings;
    }

    public abstract Type BaseType { get; }

    public FieldSettings BaseSettings { get; }

    public abstract CustomConversion WithBaseSettings(
        FieldSettings baseSettings
    );
}
