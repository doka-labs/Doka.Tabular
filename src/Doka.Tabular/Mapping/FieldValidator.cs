namespace Doka.Tabular;

internal abstract class FieldValidator
{
    protected FieldValidator(
        TabularErrorCode? code,
        bool alsoOnExport
    )
    {
        Code = code;
        AlsoOnExport = alsoOnExport;
    }

    public TabularErrorCode? Code { get; }

    public bool AlsoOnExport { get; }
}
