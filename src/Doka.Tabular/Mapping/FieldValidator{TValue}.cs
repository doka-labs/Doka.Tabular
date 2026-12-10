namespace Doka.Tabular;

/// <summary>A rule of one field over its typed value.</summary>
internal sealed class FieldValidator<TValue> : FieldValidator
{
    public FieldValidator(
        Func<TValue, bool> rule,
        TabularErrorCode? code,
        bool alsoOnExport
    ) : base(code, alsoOnExport)
    {
        Rule = rule;
    }

    public Func<TValue, bool> Rule { get; }
}
