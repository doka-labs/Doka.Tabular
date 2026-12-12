namespace Doka.Tabular;

/// <summary>A validated row ready for a write target.</summary>
internal sealed record ImportedRow<TItem>(
    TItem Item,
    long RowNumber,
    long RecordNumber,
    TabularSheetName? SheetName
)
{
    /// <summary>Gets the item with the coordinates of its record, as the report lists it.</summary>
    public TabularItemLocation<TItem> Location => new(Item, RecordNumber, RowNumber);
}
