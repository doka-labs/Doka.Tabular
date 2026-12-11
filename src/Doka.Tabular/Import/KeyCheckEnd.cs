namespace Doka.Tabular;

/// <summary>How the duplicate check of a table ended.</summary>
internal enum KeyCheckEnd
{
    /// <summary>Every key checked every row; the rejected rows carry their errors.</summary>
    Applied,

    /// <summary>The call was canceled during the check; no row of the table is released.</summary>
    Canceled,

    /// <summary>A key reader or comparer threw; the fatal error is reported and no row is released.</summary>
    Failed,
}
