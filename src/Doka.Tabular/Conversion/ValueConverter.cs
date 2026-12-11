namespace Doka.Tabular;

/// <summary>The type-independent part of a converter: registry identity, width class, and setting checks.</summary>
internal abstract class ValueConverter
{
    /// <summary>Gets whether the Excel column is numeric by default, which influences the default width.</summary>
    public virtual ExcelWidthClass WidthClass => ExcelWidthClass.Text;

    /// <summary>Returns configuration problems of the settings for this type, checked by <c>Build()</c>.</summary>
    public virtual IEnumerable<string> ValidateSettings(
        FieldSettings settings
    ) => [];

    /// <summary>Returns configuration problems that depend on the call, such as colliding translations.</summary>
    public virtual IEnumerable<string> ValidateCall(
        FieldSettings settings,
        ConversionContext context
    ) => [];
}
