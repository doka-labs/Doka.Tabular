namespace Doka.Tabular.Excel.Tests;

/// <summary>
/// Opening a workbook package: part names resolved by the Open Packaging Conventions, content types from overrides
/// and extension defaults, both relationship namespaces, the shared strings, and damaged or oversized parts.
/// </summary>
public sealed class ExcelPackageTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task OpenAsync_WorkbookAtThePackageRootWithDotSegments_ResolvesEveryPart()
    {
        // Arrange
        var parts = new Dictionary<string, string>
        {
            ["[Content_Types].xml"] =
                RawPackage.ContentTypes(
                    $"""<Default Extension="xml" ContentType="application/xml"/><Override PartName="/book.xml" ContentType="{RawPackage.WorkbookType}"/>"""),
            ["_rels/.rels"] = RawPackage.RelationshipsPart(("rId1", "officeDocument", "book.xml")),
            ["book.xml"] =
                RawPackage.WorkbookPart(
                    """<sheet name="One" sheetId="1" r:id="rId1"/><sheet name="Two" sheetId="2" r:id="rId2"/>"""),
            ["_rels/book.xml.rels"] = RawPackage.RelationshipsPart(
                ("rId1", "worksheet", "./sheets/./one.xml"),
                ("rId2", "worksheet", "../sheets/old/../two.xml"),
                ("rId3", "sharedStrings", "./strings.xml")),
            ["sheets/one.xml"] = RawPackage.SheetPart("""<row r="1"><c r="A1" t="s"><v>0</v></c></row>"""),
            ["sheets/two.xml"] = RawPackage.SheetPart("""<row r="1"><c r="A1"><v>2</v></c></row>"""),
            ["strings.xml"] = RawPackage.SharedStringsPart("<si><t>root</t></si>"),
        };

        // Act
        var (package, error) = await ExcelPackage.OpenAsync(RawWorkbook.Zip(parts), Limits(null), Token);
        await using var owned = package;

        // Assert
        Assert.Null(error);
        Assert.Equal(
            [("One", "sheets/one.xml"), ("Two", "sheets/two.xml")],
            package!.Sheets.Select(sheet => (sheet.Name.Value, sheet.PartPath)));

        Assert.Equal(["root"], package.SharedStrings);
    }

    [Fact]
    public async Task OpenAsync_WorkbookTypeFromTheExtensionDefault_IsRecognized()
    {
        // Arrange
        // WHY: Without an override, the default of the part's extension gives its content type.
        var parts = RawPackage.Standard("""<row r="1"><c r="A1"><v>1</v></c></row>""");
        parts["[Content_Types].xml"] = RawPackage.ContentTypes(
            $"""<Default Extension="xml" ContentType="{RawPackage.WorkbookType}"/>""");

        // Act
        var (package, error) = await ExcelPackage.OpenAsync(RawWorkbook.Zip(parts), Limits(null), Token);
        await using var owned = package;

        // Assert
        Assert.Null(error);
        Assert.Equal(
            ("Sheet1", ExcelVariant.Xlsx),
            (Assert.Single(package!.Sheets)
                .Name.Value, package.DetectedVariant));
    }

    [Theory]
    [InlineData("xl/workbook")]
    [InlineData("xl/workbook.bin")]
    public async Task OpenAsync_WorkbookPartWithoutAnyContentType_IsUnsupported(
        string workbookPath
    )
    {
        // Arrange
        var parts = RawPackage.Standard("""<row r="1"><c r="A1"><v>1</v></c></row>""");
        parts["[Content_Types].xml"] = RawPackage.ContentTypes(
            """<Default Extension="xml" ContentType="application/xml"/>""");

        parts["_rels/.rels"] = RawPackage.RelationshipsPart(("rId1", "officeDocument", workbookPath));
        parts[workbookPath] = parts["xl/workbook.xml"];

        // Act
        var (package, error) = await ExcelPackage.OpenAsync(RawWorkbook.Zip(parts), Limits(null), Token);

        // Assert
        Assert.Null(package);
        Assert.Equal(
            (TabularErrorCodes.Schema.UnsupportedFormat, "The ZIP container does not contain a workbook."),
            (error?.Code, error?.Message));
    }

    [Fact]
    public async Task OpenAsync_StrictRelationshipId_FindsTheSheet()
    {
        // Arrange
        var parts = RawPackage.Standard(string.Empty);
        parts["xl/workbook.xml"] = RawPackage.WorkbookPart(
            """<sheet name="Strict" sheetId="1" r:id="rId1"/>""",
            RawPackage.StrictMain,
            RawPackage.StrictRelationships);

        // Act
        var (package, error) = await ExcelPackage.OpenAsync(RawWorkbook.Zip(parts), Limits(null), Token);
        await using var owned = package;

        // Assert
        Assert.Null(error);
        Assert.Equal(
            ("Strict", "xl/worksheets/sheet1.xml"),
            Assert.Single(package!.Sheets) is var sheet
                ? (sheet.Name.Value, sheet.PartPath)
                : default);
    }

    [Fact]
    public async Task OpenAsync_SheetWithAnUnknownRelationshipId_IsNotListed()
    {
        // Arrange
        var parts = RawPackage.Standard(string.Empty);
        parts["xl/workbook.xml"] = RawPackage.WorkbookPart(
            """<sheet name="Lost" sheetId="1" r:id="rId9"/><sheet name="Kept" sheetId="2" r:id="rId1"/>""");

        // Act
        var (package, error) = await ExcelPackage.OpenAsync(RawWorkbook.Zip(parts), Limits(null), Token);
        await using var owned = package;

        // Assert
        Assert.Null(error);
        Assert.Equal(
            "Kept",
            Assert.Single(package!.Sheets)
                .Name.Value);
    }

    [Fact]
    public async Task OpenAsync_SheetWithoutName_IsListedWithAnEmptyName()
    {
        // Arrange
        var parts = RawPackage.Standard(string.Empty);
        parts["xl/workbook.xml"] = RawPackage.WorkbookPart("""<sheet sheetId="1" r:id="rId1"/>""");

        // Act
        var (package, _) = await ExcelPackage.OpenAsync(RawWorkbook.Zip(parts), Limits(null), Token);
        await using var owned = package;

        // Assert
        Assert.Equal(
            ("", "xl/worksheets/sheet1.xml"),
            Assert.Single(package!.Sheets) is var sheet
                ? (sheet.Name.Value, sheet.PartPath)
                : default);
    }

    [Fact]
    public async Task OpenAsync_MissingSharedStringsPart_IsADamagedContainer()
    {
        // Arrange
        var parts = RawPackage.Standard("""<row r="1"><c r="A1" t="s"><v>0</v></c></row>""");
        parts["xl/_rels/workbook.xml.rels"] = RawPackage.RelationshipsPart(
            ("rId1", "worksheet", "worksheets/sheet1.xml"),
            ("rId2", "sharedStrings", "sharedStrings.xml"));

        // Act
        var (package, error) = await ExcelPackage.OpenAsync(RawWorkbook.Zip(parts), Limits(null), Token);

        // Assert
        Assert.Null(package);
        Assert.Equal(
            (TabularErrorCodes.Parsing.InvalidSyntax, "The ZIP container is damaged."),
            (error?.Code, error?.Message));
    }

    [Fact]
    public async Task OpenAsync_SharedStringsBeyondTheExpansionLimit_ThrowsTheLimit()
    {
        // Arrange
        var parts = RawPackage.Standard("""<row r="1"><c r="A1" t="s"><v>0</v></c></row>""");
        parts["xl/_rels/workbook.xml.rels"] = RawPackage.RelationshipsPart(
            ("rId1", "worksheet", "worksheets/sheet1.xml"),
            ("rId2", "sharedStrings", "sharedStrings.xml"));

        parts["xl/sharedStrings.xml"] = RawPackage.SharedStringsPart(
            string.Concat(Enumerable.Repeat("<si><t>abcdefgh</t></si>", 4096)));

        // Act
        var exception = await Record.ExceptionAsync(() => ExcelPackage.OpenAsync(
            RawWorkbook.Zip(parts),
            Limits(null, maxExpandedBytes: 64 * 1024),
            Token));

        // Assert
        Assert.Equal(
            TabularErrorCodes.Resource.LimitExceeded,
            Assert.IsType<TabularResourceException>(exception)
                .Error.Code);
    }

    [Fact]
    public async Task OpenAsync_SharedStringsWithinTheExpansionLimit_AreRead()
    {
        // Arrange
        var parts = RawPackage.Standard("""<row r="1"><c r="A1" t="s"><v>0</v></c></row>""");
        parts["xl/_rels/workbook.xml.rels"] = RawPackage.RelationshipsPart(
            ("rId1", "worksheet", "worksheets/sheet1.xml"),
            ("rId2", "sharedStrings", "sharedStrings.xml"));

        parts["xl/sharedStrings.xml"] = RawPackage.SharedStringsPart(
            string.Concat(Enumerable.Repeat("<si><t>abcdefgh</t></si>", 4096)));

        // Act
        var (package, error) = await ExcelPackage.OpenAsync(
            RawWorkbook.Zip(parts),
            Limits(null, maxExpandedBytes: 256 * 1024),
            Token);

        await using var owned = package;

        // Assert
        Assert.Null(error);
        Assert.Equal(4096, package!.SharedStrings.Count(text => text == "abcdefgh"));
    }

    [Fact]
    public async Task OpenAsync_SharedStringsWithEmptyItemsAndPhoneticRuns_KeepOnlyTheText()
    {
        // Arrange
        var file = RawWorkbook.Create(
            """<row r="1"><c r="A1" t="s"><v>0</v></c></row>""",
            """<si/><si><t>東京</t><rPh sb="0" eb="2"><t>トウキョウ</t></rPh><t>駅</t></si><si><t/></si><x:si xmlns:x="urn:other"><x:t>foreign</x:t></x:si>""");

        // Act
        var (package, _) = await ExcelPackage.OpenAsync(file, Limits(null), Token);
        await using var owned = package;

        // Assert
        Assert.Equal(["", "東京駅", ""], package!.SharedStrings);
    }

    private static ResourceLimits Limits(
        long? maxFieldCharacters,
        long? maxExpandedBytes = null
    ) => new(
        ResourceLimits.DefaultBufferBytes,
        ResourceLimits.DefaultBufferBytes,
        true,
        Path.GetTempPath(),
        null,
        null,
        maxFieldCharacters,
        maxExpandedBytes);
}
