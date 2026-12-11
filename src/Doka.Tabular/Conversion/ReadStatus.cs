namespace Doka.Tabular;

/// <summary>The outcome of reading one cell.</summary>
internal enum ReadStatus
{
    Value,

    /// <summary>The text is valid but denotes no value, for example a flags list without parts.</summary>
    Empty,

    Failed,
}
