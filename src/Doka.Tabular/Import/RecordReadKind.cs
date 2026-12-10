namespace Doka.Tabular;

internal enum RecordReadKind
{
    Record,

    /// <summary>A record with a known boundary that is syntactically broken; it counts as read and rejected.</summary>
    BrokenRecord,

    /// <summary>The reader can no longer determine record boundaries; the run ends.</summary>
    Fatal,

    End,
}
