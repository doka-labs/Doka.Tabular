namespace Doka.Tabular;

internal sealed partial class ExportPlan<TSource>
{
    /// <summary>
    /// Adds the zone field of every field with <c>FileTimeZoneFrom</c> in the node and its nested nodes.
    /// </summary>
    private static void CollectTimeZones(
        MapNode node,
        Dictionary<FlatField, FlatField> zones
    )
    {
        foreach (var member in node.Members)
        {
            switch (member)
            {
                case ColumnNode { Column.Settings.ConvertedTimeZoneColumn: { } zoneKey } column:
                    // WHY: Build() checked that the zone column is a column of the same map.
                    zones[column.Field] = node
                        .Members
                        .OfType<ColumnNode>()
                        .First(zone => zone.Column.Key == zoneKey)
                        .Field;

                    break;
                case NestedNode nested:
                    CollectTimeZones(nested.Node, zones);
                    break;
            }
        }
    }

    /// <summary>
    /// The output position of the zone column of every column, -1 for a column without one; <see langword="null" />
    /// when no column takes its time zone from a column. A zone column that the export does not write is an error,
    /// because the written local times could not be read back.
    /// </summary>
    private static int[]? TimeZonePositions(
        List<ExportColumn> columns,
        Dictionary<FlatField, FlatField> zones,
        List<TabularError> errors
    )
    {
        if (zones.Count == 0)
        {
            return null;
        }

        int[]? positions = null;

        // WHY: Lists are read by index throughout Tabular; foreach is kept for arrays, spans, and sequences.
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var position = 0; position < columns.Count; position++)
        {
            if (columns[position].Field is not { } field
                || !zones.TryGetValue(field, out var zoneField))
            {
                continue;
            }

            var zonePosition = columns.FindIndex(column => ReferenceEquals(column.Field, zoneField));
            if (zonePosition < 0)
            {
                errors.Add(
                    TabularError.Configuration(
                        $"The column {field.Key} takes its time zone from {zoneField.Key}, which this export does not write.",
                        new TabularErrorLocation
                        {
                            ColumnKey = field.Key,
                            PropertyPath = field.Path,
                        }));

                continue;
            }

            if (positions is null)
            {
                positions = new int[columns.Count];
                Array.Fill(positions, -1);
            }

            positions[position] = zonePosition;
        }

        return positions;
    }

    /// <summary>Gives the formatter of every column with a zone column the slot of that column.</summary>
    private static void ReadTimeZones(
        List<ExportColumn> columns,
        ValueSlot?[] slots,
        int[]? zonePositions
    )
    {
        if (zonePositions is null)
        {
            return;
        }

        for (var position = 0; position < zonePositions.Length; position++)
        {
            if (zonePositions[position] is not (>= 0 and var zonePosition))
            {
                continue;
            }

            columns[position].Formatter!.ReadTimeZoneFrom(
                (ValueSlot<string>)slots[zonePosition]!,
                columns[zonePosition].Field!.Settings);
        }
    }
}
