namespace Doka.Tabular;

/// <summary>Decision of the write target before reading: configuration errors and the journal gate.</summary>
internal sealed class SinkPreparation
{
    public List<TabularError> Errors { get; } = [];

    public ImportGate Gate { get; set; } = ImportGate.Proceed;

    public ImportJournalResult? Journal { get; set; }

    public TabularError? Fatal { get; set; }

    public bool Canceled { get; set; }
}
