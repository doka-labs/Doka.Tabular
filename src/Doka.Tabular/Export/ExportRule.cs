namespace Doka.Tabular;

/// <summary>A rule over several members that runs on export, with the readers and slots of its members.</summary>
internal sealed record ExportRule(
    int Role,
    CrossRule Rule,
    SlotReader[] Readers,
    ValueSlot[] Slots,
    TabularPropertyPath Path,
    ColumnKey? Key
);
