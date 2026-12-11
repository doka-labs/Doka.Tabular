namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Behavior when the same bytes were already imported in the same journal and scope.</summary>
[PublicAPI]
public enum ImportDuplicateBehavior
{
    /// <summary>Nothing is read or written; the report refers to the existing import.</summary>
    Skip = 0,

    /// <summary>The call is rejected as a duplicate.</summary>
    Reject = 1,
}
