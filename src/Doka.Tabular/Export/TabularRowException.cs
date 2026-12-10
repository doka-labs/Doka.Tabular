namespace Doka.Tabular;

/// <summary>Thrown by a table writer for a data-dependent problem of one row, such as an Excel cell limit.</summary>
internal sealed class TabularRowException : Exception
{
    public TabularRowException(
        TabularError error
    ) : base(error.Message)
    {
        Error = error;
    }

    public TabularError Error { get; }
}
