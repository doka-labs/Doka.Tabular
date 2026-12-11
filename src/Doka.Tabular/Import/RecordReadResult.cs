namespace Doka.Tabular;

internal readonly record struct RecordReadResult(
    RecordReadKind Kind,
    SourceRecord? Record,
    TabularError? Error
)
{
    public long? BrokenRecordStart { get; init; }

    public static RecordReadResult EndOfData { get; } = new(RecordReadKind.End, null, null);

    public static RecordReadResult Of(
        SourceRecord record
    ) => new(RecordReadKind.Record, record, null);

    public static RecordReadResult Broken(
        TabularError error
    ) => new(RecordReadKind.BrokenRecord, null, error);

    public static RecordReadResult FatalError(
        TabularError error
    ) => new(RecordReadKind.Fatal, null, error);
}
