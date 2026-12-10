namespace Doka.Tabular;

/// <summary>How source columns are bound to mapped fields.</summary>
[PublicAPI]
public enum ColumnBinding
{
    /// <summary>No header row; the first row is a record; binding by position.</summary>
    ByIndex,

    /// <summary>A header row exists and is skipped; binding by position.</summary>
    ByIndexWithHeader,

    /// <summary>A header row exists and binds the configured headers; columns may be reordered.</summary>
    ByHeaderName,
}
