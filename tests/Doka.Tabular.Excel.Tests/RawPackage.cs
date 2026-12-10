namespace Doka.Tabular.Excel.Tests;

/// <summary>
/// Builds the parts of a minimal workbook package as a mutable set, so a test can move, drop, or replace single parts
/// that <see cref="RawWorkbook" /> keeps fixed.
/// </summary>
internal static class RawPackage
{
    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    public const string StrictMain = "http://purl.oclc.org/ooxml/spreadsheetml/main";

    public const string WorkbookType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml";

    private const string Relationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    public const string StrictRelationships = "http://purl.oclc.org/ooxml/officeDocument/relationships";

    private const string Header = """<?xml version="1.0" encoding="UTF-8"?>""";

    /// <summary>The content types part with the given defaults and overrides.</summary>
    public static string ContentTypes(
        string entries
    ) => $"""{Header}<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>{entries}</Types>""";

    /// <summary>A relationships part; each entry is an id, a type suffix such as <c>worksheet</c>, and a target.</summary>
    public static string RelationshipsPart(
        params (string Id, string Type, string Target)[] relations
    ) => $"""{Header}<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">{string.Concat(relations.Select(relation => $"""<Relationship Id="{relation.Id}" Type="{Relationships}/{relation.Type}" Target="{relation.Target}"/>"""))}</Relationships>""";

    /// <summary>A workbook part with the given sheet elements.</summary>
    public static string WorkbookPart(
        string sheets,
        string mainNamespace = Main,
        string relationshipNamespace = Relationships
    ) => $"""{Header}<workbook xmlns="{mainNamespace}" xmlns:r="{relationshipNamespace}"><sheets>{sheets}</sheets></workbook>""";

    /// <summary>A worksheet part with the given rows.</summary>
    public static string SheetPart(
        string rows,
        string mainNamespace = Main
    ) => $"""{Header}<worksheet xmlns="{mainNamespace}"><sheetData>{rows}</sheetData></worksheet>""";

    /// <summary>A shared strings part with the given items.</summary>
    public static string SharedStringsPart(
        string items
    ) => $"""{Header}<sst xmlns="{Main}">{items}</sst>""";

    /// <summary>
    /// The parts of a workbook at <c>xl/workbook.xml</c> with one sheet <c>Sheet1</c> at
    /// <c>xl/worksheets/sheet1.xml</c> and the given rows; no shared strings and no styles.
    /// </summary>
    public static Dictionary<string, string> Standard(
        string rows
    ) => new()
    {
        ["[Content_Types].xml"] =
            ContentTypes(
                $"""<Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="{WorkbookType}"/>"""),
        ["_rels/.rels"] = RelationshipsPart(("rId1", "officeDocument", "xl/workbook.xml")),
        ["xl/workbook.xml"] = WorkbookPart("""<sheet name="Sheet1" sheetId="1" r:id="rId1"/>"""),
        ["xl/_rels/workbook.xml.rels"] = RelationshipsPart(("rId1", "worksheet", "worksheets/sheet1.xml")),
        ["xl/worksheets/sheet1.xml"] = SheetPart(rows),
    };
}
