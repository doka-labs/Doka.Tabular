namespace Doka.Tabular.Samples.MinimalApi;

/// <summary>Maps, header texts, and the application's in-memory contact list.</summary>
public static class ContactCatalog
{
    public static readonly TabularMap<Contact> Map = TabularMap
        .For<Contact>()
        .Column(
            x => x.Number,
            index: 0,
            key: ColumnKey.Create("number"),
            configure: c => c
                .Header("number")
                .HeaderTranslationKey("number")
                .Validate(number => number > 0))
        .Column(
            x => x.Email,
            index: 1,
            key: ColumnKey.Create("email"),
            configure: c => c
                .Header("email")
                .HeaderTranslationKey("email")
                .Required())
        .Column(
            x => x.FirstName,
            index: 2,
            key: ColumnKey.Create("firstName"),
            configure: c => c
                .Header("first_name")
                .HeaderTranslationKey("firstName"))
        .Column(
            x => x.LastName,
            index: 3,
            key: ColumnKey.Create("lastName"),
            configure: c => c
                .Header("last_name")
                .HeaderTranslationKey("lastName"))
        .Column(
            x => x.Since,
            index: 4,
            key: ColumnKey.Create("since"),
            configure: c => c
                .Header("since")
                .HeaderTranslationKey("since")
                .ExcelNumberFormat("dd.mm.yyyy"))
        .Column(
            x => x.FullName,
            index: 5,
            key: ColumnKey.Create("fullName"),
            configure: c => c
                .Header("full_name")
                .HeaderTranslationKey("fullName")
                .ExportOnly())
        .Build();

    public static IReadOnlyDictionary<string, string>? Headers(
        string language
    ) => language switch
    {
        "en" => new Dictionary<string, string>
        {
            ["number"] = "Number",
            ["email"] = "Email",
            ["firstName"] = "First name",
            ["lastName"] = "Last name",
            ["since"] = "Since",
            ["fullName"] = "Name",
        },
        _ => null,
    };

    public static ReportResponse Response<T>(
        ImportReport<T> report
    ) => new(
        report.Diagnostics.OperationId,
        report.Status.ToString(),
        report.RowsImported,
        report.TotalErrorCount,
        Errors(report.Errors));

    public static ReportResponse Response(
        ExportReport report
    ) => new(
        report.Diagnostics.OperationId,
        report.Status.ToString(),
        report.RowsWritten,
        report.TotalErrorCount,
        Errors(report.Errors));

    private static List<ErrorResponse> Errors(
        IEnumerable<TabularError> errors
    ) =>
    [
        .. errors.Select(error => new ErrorResponse(
            error.Code.Value,
            error.Location.RowNumber,
            error.Location.ColumnIndex,
            error.Location.PropertyPath?.Value)),
    ];
}
