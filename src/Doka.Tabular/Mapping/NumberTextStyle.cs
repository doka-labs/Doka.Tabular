namespace Doka.Tabular;

/// <summary>How numbers are written and read as text.</summary>
[PublicAPI]
public enum NumberTextStyle
{
    /// <summary>Plain decimal text.</summary>
    Plain,

    /// <summary>The culture's percent sign is required; the value is divided by 100 exactly once.</summary>
    Percent,

    /// <summary>The culture's currency symbol is required; no currency conversion takes place.</summary>
    Currency,
}
