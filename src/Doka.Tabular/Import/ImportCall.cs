namespace Doka.Tabular;

/// <summary>State shared by the sinks of one import call, such as one context and transaction per database description.</summary>
internal sealed class ImportCall
{
    public Dictionary<object, object> Shared { get; } = [];
}
