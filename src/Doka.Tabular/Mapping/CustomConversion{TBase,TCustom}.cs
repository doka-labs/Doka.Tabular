namespace Doka.Tabular;

internal sealed class CustomConversion<TBase, TCustom> : CustomConversion
{
    public CustomConversion(
        Func<TBase, TCustom> read,
        Func<TCustom, TBase> write,
        FieldSettings baseSettings
    ) : base(baseSettings)
    {
        Read = read;
        Write = write;
    }

    public override Type BaseType => typeof(TBase);

    public Func<TBase, TCustom> Read { get; }

    public Func<TCustom, TBase> Write { get; }

    public override CustomConversion WithBaseSettings(
        FieldSettings baseSettings
    ) => new CustomConversion<TBase, TCustom>(Read, Write, baseSettings);
}
