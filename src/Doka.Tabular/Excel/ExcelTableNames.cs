namespace Doka.Tabular.Excel;

/// <summary>Assigns table names workbook-wide: explicit names must be unique, automatic ones count up.</summary>
internal sealed class ExcelTableNames
{
    private readonly HashSet<ExcelTableName> _used = [];
    private int _automatic;

    public ExcelTableName Assign(
        ExcelTableName? requested,
        TabularErrorLocation location,
        List<TabularError> errors
    )
    {
        if (requested is not null)
        {
            if (!_used.Add(requested))
            {
                errors.Add(
                    TabularError.Configuration(
                        $"The table name {requested} is used more than once in the workbook.",
                        location));
            }

            return requested;
        }

        while (true)
        {
            _automatic++;
            var candidate = ExcelTableName.Automatic(
                _automatic == 1
                    ? "TabularExport"
                    : $"TabularExport_{_automatic.ToString(CultureInfo.InvariantCulture)}");

            if (_used.Add(candidate))
            {
                return candidate;
            }
        }
    }
}
