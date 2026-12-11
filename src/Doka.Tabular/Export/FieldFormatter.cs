namespace Doka.Tabular;

/// <summary>Formats the typed value of one exported field for one call.</summary>
internal abstract class FieldFormatter
{
    protected FieldFormatter(
        FlatField field
    )
    {
        Field = field;
    }

    protected FlatField Field { get; }

    /// <summary>Gets whether the field has rules that also run on export.</summary>
    public abstract bool HasExportRules { get; }

    /// <summary>
    /// Formats the slot value into a cell; the text is appended to <paramref name="output" />. A cancellation of the
    /// call inside an application function passes on.
    /// </summary>
    public abstract bool TryFormat(
        ValueSlot slot,
        ConversionContext context,
        TextBuffer output,
        CancellationToken callCancellationToken,
        out OutputCell cell,
        out ConversionFailure failure
    );

    /// <summary>
    /// Takes the time zone of each record from the slot of the zone column, which the export reads before this field.
    /// </summary>
    /// <param name="zoneSlot">The slot of the zone column.</param>
    /// <param name="zoneSettings">The settings of the zone column.</param>
    public abstract void ReadTimeZoneFrom(
        ValueSlot<string> zoneSlot,
        FieldSettings zoneSettings
    );

    /// <summary>Runs the rules that also apply on export; returns the violated rule, or throws its exception.</summary>
    public abstract FieldValidator? FirstViolated(
        ValueSlot slot
    );
}
