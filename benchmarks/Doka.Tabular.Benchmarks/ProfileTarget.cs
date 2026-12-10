namespace Doka.Tabular.Benchmarks;

/// <summary>Where the imported records go, or where the exported file is stored.</summary>
public enum ProfileTarget
{
    /// <summary>Format processing only.</summary>
    None,

    /// <summary>Import into an EF Core target on SQLite.</summary>
    EntityFramework,

    /// <summary>Export into a file store.</summary>
    FileStore,
}
