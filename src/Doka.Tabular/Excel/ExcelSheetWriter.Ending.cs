using System.Xml;

// WHY: These writers write into the XmlWriter buffer of a ZIP entry whose output lands in the workbook's drain
// buffer first (AsyncDrainStream); element writes never reach the caller's stream synchronously, and the flushes
// that move data on are asynchronous.
// ReSharper disable MethodHasAsyncOverload

namespace Doka.Tabular.Excel;

internal sealed partial class ExcelSheetWriter
{
    /// <summary>The range of header and data rows; an empty table still spans its first row.</summary>
    private string DataRange()
    {
        var headerRows = _plan.WriteHeader
            ? 1
            : 0;

        var lastRow = _plan.Layout.StartRow + headerRows + _dataRows - 1;
        var firstColumn = _plan.Layout.StartColumn - 1;
        var lastColumn = firstColumn + Math.Max(_plan.Columns.Count, 1) - 1;

        return
            $"{ExcelXml.Reference(firstColumn, _plan.Layout.StartRow)}:{ExcelXml.Reference(lastColumn, Math.Max(lastRow, _plan.Layout.StartRow))}";
    }

    /// <summary>Writes the sheet filter or the table part reference and closes the worksheet element.</summary>
    private static void WriteSheetEnd(
        XmlWriter xml,
        string range,
        bool sheetFilter,
        bool tablePart
    )
    {
        if (sheetFilter)
        {
            xml.WriteStartElement("autoFilter", MainNamespace);
            xml.WriteAttributeString("ref", range);
            xml.WriteEndElement();
        }

        if (tablePart)
        {
            xml.WriteStartElement("tableParts", MainNamespace);
            xml.WriteAttributeString("count", "1");
            xml.WriteStartElement("tablePart", MainNamespace);
            xml.WriteAttributeString(
                "id",
                "http://schemas.openxmlformats.org/officeDocument/2006/relationships",
                "rId1");

            xml.WriteEndElement();
            xml.WriteEndElement();
        }

        xml.WriteEndElement();
        xml.WriteEndDocument();
    }

    private async Task CloseEntryAsync(
        XmlWriter xml,
        CancellationToken cancellationToken
    )
    {
        await xml
            .FlushAsync()
            .ConfigureAwait(false);

        await xml
            .DisposeAsync()
            .ConfigureAwait(false);

        await _entry!
            .DisposeAsync()
            .ConfigureAwait(false);

        await _workbook
            .DrainAsync(force: true, cancellationToken)
            .ConfigureAwait(false);

        _xml = null;
        _entry = null;
    }

    /// <summary>Writes the relationship of the sheet to its table and the table part itself.</summary>
    private async Task WriteTablePartsAsync(
        int id,
        string range,
        bool filter,
        CancellationToken cancellationToken
    )
    {
        var number = id.ToString(CultureInfo.InvariantCulture);
        await _workbook
            .WriteEntryAsync(
                $"xl/worksheets/_rels/sheet{_index}.xml.rels",
                ExcelWorkbookWriter.Raw(
                    "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                    + $"<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/table\" Target=\"../tables/table{number}.xml\"/>"
                    + "</Relationships>"),
                cancellationToken)
            .ConfigureAwait(false);

        await _workbook
            .WriteEntryAsync($"xl/tables/table{number}.xml", TableXml(id, range, filter), cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Writes the column widths: the configured width, otherwise the width measured from the sample.</summary>
    private void WriteColumns(
        XmlWriter xml
    )
    {
        if (_plan.Columns.Count == 0)
        {
            return;
        }

        xml.WriteStartElement("cols", MainNamespace);
        for (var position = 0; position < _plan.Columns.Count; position++)
        {
            var width = LayoutOf(_plan.Columns[position])
                    ?.Width
                ?? _widths[position];

            var number = (_plan.Layout.StartColumn + position).ToString(CultureInfo.InvariantCulture);
            xml.WriteStartElement("col", MainNamespace);
            xml.WriteAttributeString("min", number);
            xml.WriteAttributeString("max", number);
            xml.WriteAttributeString("width", width.ToString("0.##", CultureInfo.InvariantCulture));
            xml.WriteAttributeString("customWidth", "1");
            xml.WriteEndElement();
        }

        xml.WriteEndElement();
    }
}
