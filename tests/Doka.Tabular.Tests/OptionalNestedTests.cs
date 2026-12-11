using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// An optional nested record is null only when every field it maps, also in its composed values and its own nested
/// records, is present and empty; a filled part, a filled inner record, or a number cell creates it, and a missing
/// CSV field rejects the record.
/// </summary>
public sealed class OptionalNestedTests
{
    private static readonly TabularMap<Place> s_place = TabularMap
        .For<Place>()
        .Column(x => x.City, index: 0, key: ColumnKey.Create("city"), configure: c => c.Header("City"))
        .Build();

    private static readonly TabularMap<Wallet> s_wallet = TabularMap
        .For<Wallet>()
        .Compose(
            x => x.Balance,
            c => c.Field<decimal?>(index: 0, key: ColumnKey.Create("amount"), configure: f => f.Header("Amount")),
            c => c.Field<string>(index: 1, key: ColumnKey.Create("currency"), configure: f => f.Header("Currency")),
            read: (amount, currency) => new Money(amount ?? 0m, currency),
            write: money => (money.Amount, money.Currency))
        .Nested(x => x.Place, s_place, e => e.StartIndex(2))
        .Build();

    private static readonly TabularMap<Holder> s_holder = TabularMap
        .For<Holder>()
        .Column(x => x.Name, index: 0, configure: c => c.Header("Name"))
        .Nested(x => x.Wallet, s_wallet, e => e.StartIndex(1))
        .Build();

    [Fact]
    public async Task ImportAsync_OptionalNestedWithEmptyPartsAndEmptyInnerRecord_IsNull()
    {
        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("Ada,,,"), s_holder, Token);

        // Assert
        Assert.Equal([new Holder("Ada", null)], report.Items);
    }

    [Fact]
    public async Task ImportAsync_OptionalNestedWithAFilledComposedPart_IsCreated()
    {
        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("Ada,5,,"), s_holder, Token);

        // Assert
        Assert.Equal([new Holder("Ada", new Wallet(new Money(5m, ""), new Place("")))], report.Items);
    }

    [Fact]
    public async Task ImportAsync_OptionalNestedWithAFilledInnerRecord_IsCreated()
    {
        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("Ada,,,Bonn"), s_holder, Token);

        // Assert
        Assert.Equal([new Holder("Ada", new Wallet(new Money(0m, ""), new Place("Bonn")))], report.Items);
    }

    [Fact]
    public async Task ImportAsync_OptionalNestedWithAMissingCsvField_RejectsTheRecord()
    {
        // Act
        var report = await CsvInstance.ImportAsync(
            TestInput.Utf8("Ada,,"),
            s_holder,
            new CsvImportOptions { Strategy = ImportStrategy.Partial },
            Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal((1L, 3), (error.Location.RowNumber!.Value, error.Location.ColumnIndex!.Value));
        Assert.Empty(report.Items!);
    }

    [Fact]
    public async Task ImportAsync_OptionalNestedWhoseOptionalHeaderIsMissing_IsNullWhenTheOtherFieldsAreEmpty()
    {
        // Arrange
        var place = TabularMap
            .For<Place>()
            .Column(
                x => x.City,
                index: 0,
                key: ColumnKey.Create("city"),
                configure: c => c
                    .Header("City")
                    .OptionalHeader())
            .Build();

        var holder = TabularMap
            .For<Holder>()
            .Column(x => x.Name, index: 0, configure: c => c.Header("Name"))
            .Nested(
                x => x.Wallet,
                TabularMap
                    .For<Wallet>()
                    .Compose(
                        x => x.Balance,
                        c => c.Field<decimal?>(
                            index: 0,
                            key: ColumnKey.Create("amount"),
                            configure: f => f.Header("Amount")),
                        c => c.Field<string>(
                            index: 1,
                            key: ColumnKey.Create("currency"),
                            configure: f => f.Header("Currency")),
                        read: (amount, currency) => new Money(amount ?? 0m, currency),
                        write: money => (money.Amount, money.Currency))
                    .Nested(x => x.Place, place, e => e.StartIndex(2))
                    .Build(),
                e => e.StartIndex(1))
            .Build();

        // Act
        var report = await CsvInstance.ImportAsync(
            TestInput.Utf8("Name,Amount,Currency\nAda,,"),
            holder,
            new CsvImportOptions { Binding = ColumnBinding.ByHeaderName },
            Token);

        // Assert
        Assert.Equal([new Holder("Ada", null)], report.Items);
    }

    [Fact]
    public async Task ImportAsync_OptionalNestedWithANumberCell_IsCreated()
    {
        // Act
        var report = await ExcelInstance.Format.ImportAsync(
            Workbook(("Sheet1", [["Ada", 5, "", ""]])),
            s_holder,
            Token);

        // Assert
        Assert.Equal([new Holder("Ada", new Wallet(new Money(5m, ""), new Place("")))], report.Items);
    }

    private sealed record Holder(
        string Name,
        Wallet? Wallet
    );

    private sealed record Wallet(
        Money Balance,
        Place Place
    );

    private sealed record Money(
        decimal Amount,
        string Currency
    );

    private sealed record Place(string City);
}
