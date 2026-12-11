namespace Doka.Tabular;

/// <summary>A rule over several members; <see cref="Rule" /> reads the member slots in member order.</summary>
internal sealed class CrossRule
{
    public CrossRule(
        IReadOnlyList<MapMember> members,
        Func<ValueSlot[], bool> rule,
        TabularErrorCode? code,
        bool alsoOnExport
    )
    {
        Members = members;
        Rule = rule;
        Code = code;
        AlsoOnExport = alsoOnExport;
    }

    public IReadOnlyList<MapMember> Members { get; }

    public Func<ValueSlot[], bool> Rule { get; }

    public TabularErrorCode? Code { get; }

    public bool AlsoOnExport { get; }
}
