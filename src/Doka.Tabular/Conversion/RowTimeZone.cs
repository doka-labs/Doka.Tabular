namespace Doka.Tabular;

/// <summary>
/// The time zone of a field with <c>FileTimeZoneFrom</c> in the current row: the zone the zone column names, or the
/// file time zone of the field when that column is empty. An instance belongs to one reader or formatter of one call.
/// </summary>
internal sealed class RowTimeZone
{
    private readonly FieldSettings _settings;
    private readonly FieldSettings _zoneSettings;
    private readonly ValueSlot<string> _zoneSlot;
    private readonly Dictionary<TimeZoneInfo, FieldSettings> _zoned = new(ReferenceEqualityComparer.Instance);

    /// <param name="settings">The conversion settings of the time field.</param>
    /// <param name="zoneSlot">The slot that holds the value of the zone column for the current row.</param>
    /// <param name="zoneSettings">The settings of the zone column.</param>
    public RowTimeZone(
        FieldSettings settings,
        ValueSlot<string> zoneSlot,
        FieldSettings zoneSettings
    )
    {
        _settings = settings;
        _zoneSlot = zoneSlot;
        _zoneSettings = zoneSettings;
    }

    /// <summary>
    /// Gets the zone value of the current row as released source value: only for a zone column with
    /// <c>IncludeSourceValue()</c>, because the value belongs to that column.
    /// </summary>
    public string? ReleasedZoneText => _zoneSettings.IncludeSourceValue
        ? _zoneSlot.Value
        : null;

    /// <summary>
    /// The conversion settings of the time field with the zone of the current row as its file time zone; an unknown
    /// zone, or an empty one without a file time zone of the field, is a failure of the time field.
    /// </summary>
    public bool TrySettings(
        ConversionContext context,
        out FieldSettings settings,
        out ConversionFailure failure
    )
    {
        failure = default;
        settings = _settings;
        var id = _zoneSlot.Value.AsSpan();
        if (context.TrimFor(_zoneSettings.TrimRuleSettings))
        {
            id = id.Trim();
        }

        if (id.IsEmpty)
        {
            if (_settings.FileTimeZone is not null)
            {
                return true;
            }

            failure = ConversionFailure.InvalidFormat(
                "The time zone column of the row is empty and the field has no file time zone.");

            return false;
        }

        if (!context.TryFindTimeZone(id, out var zone))
        {
            failure = new ConversionFailure(
                TabularErrorCodes.Conversion.UnknownTimeZone,
                "The time zone is not known on this system.");

            return false;
        }

        // WHY: The field settings with the zone as file time zone apply every rule of a fixed file zone unchanged;
        // one copy per zone and call keeps a repeated zone free of allocations.
        if (!_zoned.TryGetValue(zone, out var zoned))
        {
            zoned = _settings.Clone();
            zoned.FileTimeZone = zone;
            zoned.RowZone = null;
            _zoned.Add(zone, zoned);
        }

        settings = zoned;

        return true;
    }
}
