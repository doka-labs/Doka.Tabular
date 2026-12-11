namespace Doka.Tabular;

/// <summary>Error strategy of an import.</summary>
[PublicAPI]
public enum ImportStrategy
{
    /// <summary>One error and nothing is taken over.</summary>
    Strict,

    /// <summary>Rows with errors are skipped; the logical record is the unit.</summary>
    Partial,
}
