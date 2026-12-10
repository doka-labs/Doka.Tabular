namespace Doka.Tabular;

/// <summary>Creates a record from the member slots of a node.</summary>
internal delegate object RecordCreator(
    ValueSlot[] slots
);
