namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Outcome recorded by <c>ResolveImportAsync</c>.</summary>
[PublicAPI]
public enum ImportResolutionOutcome
{
    /// <summary>The application confirms that no data was committed; the claim is released.</summary>
    NoChanges = 0,

    /// <summary>The application confirms that data was committed; the file counts as imported.</summary>
    Imported = 1,
}
