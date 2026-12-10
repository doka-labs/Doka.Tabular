namespace Doka.Tabular;

/// <summary>
/// The value types of one field: the converter type, the base type (the converter type or its nullable form, or the
/// base type of a custom conversion), and the property type. Created once per field by <c>Build()</c>.
/// </summary>
[RequiresDynamicCode("The codec is a generic type closed over the field types at run time.")]
[RequiresUnreferencedCode("The codec binds the field types by reflection.")]
internal abstract class FieldCodec
{
    public abstract Type ValueType { get; }

    public static FieldCodec Create(
        Type valueType,
        CustomConversion? conversion
    )
    {
        var baseType = conversion?.BaseType ?? valueType;
        var core = Nullable.GetUnderlyingType(baseType) ?? baseType;

        return (FieldCodec)Activator.CreateInstance(typeof(FieldCodec<,,>).MakeGenericType(core, baseType, valueType))!;
    }

    public abstract FieldReader CreateReader(
        FlatField field,
        ValueConverter converter,
        int columnIndex,
        string? fileHeader
    );

    public abstract FieldFormatter CreateFormatter(
        FlatField field,
        ValueConverter converter
    );
}
