using System.Data.Common;
using System.Linq;
using Doka.Tabular.Csv;
using Doka.Tabular.Testing;
using JetBrains.Annotations;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace Doka.Tabular.EntityFrameworkCore.Tests;

/// <summary>
/// A target reads its set, matches the row by its pairs, and creates or finds the entity; application functions that
/// fail or return nothing, empty key fields, and a model the match does not fit are reported, not written.
/// </summary>
public sealed class WriteTargetTests
{
    private static readonly CsvFormat s_csv = new(new CsvFormatOptions());

    private static readonly CsvImportOptions s_partial = new() { Strategy = ImportStrategy.Partial };

    private static readonly TabularMap<ItemDto> s_items = TabularMap
        .For<ItemDto>()
        .Column(x => x.Number, index: 0)
        .Column(x => x.Code, index: 1, configure: c => c.NullText("NULL"))
        .Column(x => x.Name, index: 2)
        .Build();

    private static readonly TabularMap<Item> s_entities = TabularMap
        .For<Item>()
        .Column(x => x.Number, index: 0)
        .Column(x => x.Code, index: 1)
        .Column(x => x.Name, index: 2)
        .Build();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ImportAsync_NullMatchField_IsARowErrorAtThatField()
    {
        // Arrange
        await using var sqlite = await OpenAsync<ItemContext>();
        await using var context = new ItemContext(Options<ItemContext>(sqlite));
        var target = TabularDatabase
            .ForContext(context)
            .PrepareUpsert(
                set: items => items.Items,
                match: CodeMatch(),
                create: Item.From,
                update: (item, dto) => item.Name = dto.Name);

        // Act
        var report = await s_csv.ImportAsync(
            TestInput.Utf8("1,NULL,Empty\n2,c2,Second"),
            s_items,
            target,
            s_partial,
            Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (TabularErrorCodes.Key.Incomplete, 1L, "Code"),
            (error.Code, error.Location.RecordNumber, error.Location.PropertyPath?.ToString()));

        Assert.Equal(["c2"], await CodesAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_LookupWithNullMatchField_IsARowErrorAtThatField()
    {
        // Arrange
        await using var sqlite = await OpenAsync<ItemContext>();
        await SeedAsync(
            sqlite,
            new Item
            {
                Number = 1,
                Code = "c1",
                Name = "Stored",
            });

        await using var context = new ItemContext(Options<ItemContext>(sqlite));

        // WHY: A lookup gives the import no source key, so the empty field reaches the match of the target.
        var lookup = TabularDatabase
            .ForContext(context)
            .PrepareLookup(set: items => items.Items, match: CodeMatch());

        // Act
        var report = await s_csv.ImportAsync(TestInput.Utf8("1,NULL,Row\n2,c1,Row"), s_items, lookup, s_partial, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (TabularErrorCodes.Key.Incomplete, 1L, "Code"),
            (error.Code, error.Location.RecordNumber, error.Location.PropertyPath?.ToString()));
    }

    [Fact]
    public async Task ImportAsync_LookupComparerThrows_FailsWithACallbackError()
    {
        // Arrange
        await using var sqlite = await OpenAsync<ItemContext>();
        await SeedAsync(
            sqlite,
            new Item
            {
                Number = 1,
                Code = "c1",
                Name = "Stored",
            });

        await using var context = new ItemContext(Options<ItemContext>(sqlite));
        var lookup = TabularDatabase
            .ForContext(context)
            .PrepareLookup(set: items => items.Items, match: CodeMatch(new ThrowingComparer()));

        // Act
        var report = await s_csv.ImportAsync(TestInput.Utf8("1,c1,Row"), s_items, lookup, s_partial, Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Callback.Failed),
            (report.Status, report.FatalError?.Code));

        Assert.Contains("comparer", report.FatalError?.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ImportAsync_SetFunctionThrows_FailsWithACallbackErrorAndWritesNothing()
    {
        // Arrange
        await using var sqlite = await OpenAsync<ItemContext>();
        await using var context = new ItemContext(Options<ItemContext>(sqlite));
        var target = TabularDatabase
            .ForContext(context)
            .PrepareInsert<ItemDto, Item>(set: _ => throw new InvalidOperationException("No set."), create: Item.From);

        // Act
        var report = await s_csv.ImportAsync(TestInput.Utf8("1,c1,First"), s_items, target, s_partial, Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Callback.Failed),
            (report.Status, report.FatalError?.Code));

        Assert.Empty(await CodesAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_CreateFunctionReturnsNull_FailsWithAnInvalidResultAndWritesNothing()
    {
        // Arrange
        await using var sqlite = await OpenAsync<ItemContext>();
        await using var context = new ItemContext(Options<ItemContext>(sqlite));
        var target = TabularDatabase
            .ForContext(context)
            .PrepareInsert<ItemDto, Item>(set: items => items.Items, create: _ => null!);

        // Act
        var report = await s_csv.ImportAsync(TestInput.Utf8("1,c1,First"), s_items, target, s_partial, Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Callback.InvalidResult),
            (report.Status, report.FatalError?.Code));

        Assert.Empty(await CodesAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_InsertOfRecordsThatAreEntities_StoresEachRecordAsItIs()
    {
        // Arrange
        await using var sqlite = await OpenAsync<ItemContext>();
        await using var context = new ItemContext(Options<ItemContext>(sqlite));
        var target = TabularDatabase
            .ForContext(context)
            .PrepareInsert<Item>(set: items => items.Items);

        // Act
        var report = await s_csv.ImportAsync(TestInput.Utf8("1,c1,First\n2,c2,Second"), s_entities, target, Token);

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 2L), (report.Status, report.RowsImported));
        Assert.Equal(["1:c1:First", "2:c2:Second"], await ItemsAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_UpsertOfRecordsThatAreEntities_UpdatesTheExistingAndInsertsTheNew()
    {
        // Arrange
        await using var sqlite = await OpenAsync<ItemContext>();
        await SeedAsync(
            sqlite,
            new Item
            {
                Number = 1,
                Code = "c1",
                Name = "Old",
            });

        await using var context = new ItemContext(Options<ItemContext>(sqlite));
        var target = TabularDatabase
            .ForContext(context)
            .PrepareUpsert(
                set: items => items.Items,
                match: TabularMatch
                    .For<Item, Item>(s_entities)
                    .Part(record => record.Number, item => item.Number)
                    .Build(),
                update: (item, record) => item.Name = record.Name);

        // Act
        var report = await s_csv.ImportAsync(TestInput.Utf8("1,c1,New\n2,c2,Second"), s_entities, target, Token);

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 2L), (report.Status, report.RowsImported));
        Assert.Equal(["1:c1:New", "2:c2:Second"], await ItemsAsync(sqlite));
    }

    [Fact]
    public void PrepareUpsert_RecordsThatAreEntitiesWithoutMatch_ThrowsForTheMatch()
    {
        // Arrange
        var database = TabularDatabase.ForFactory(new ItemFactory());

        // Act
        var exception = Record.Exception(() => database.PrepareUpsert<Item>(
            set: items => items.Items,
            match: null!,
            update: (_, _) => { }));

        // Assert
        Assert.Equal(
            "match",
            Assert.IsType<ArgumentNullException>(exception)
                .ParamName);
    }

    [Fact]
    public void PrepareUpsert_RecordsThatAreEntitiesWithoutUpdate_ThrowsForTheUpdate()
    {
        // Arrange
        var database = TabularDatabase.ForFactory(new ItemFactory());
        var match = TabularMatch
            .For<Item, Item>(s_entities)
            .Part(record => record.Number, item => item.Number)
            .Build();

        // Act
        var exception = Record.Exception(() => database.PrepareUpsert(
            set: items => items.Items,
            match: match,
            update: null!));

        // Assert
        Assert.Equal(
            "update",
            Assert.IsType<ArgumentNullException>(exception)
                .ParamName);
    }

    [Fact]
    public async Task ImportAsync_EntityTypeOutsideTheModel_FailsBeforeWriting()
    {
        // Arrange
        await using var sqlite = await OpenAsync<ItemContext>();
        await using var context = new ItemContext(Options<ItemContext>(sqlite));
        var target = TabularDatabase
            .ForContext(context)
            .PrepareInsert<ItemDto, Stray>(set: items => items.Set<Stray>(), create: _ => new Stray());

        // Act
        var report = await s_csv.ImportAsync(TestInput.Utf8("1,c1,First"), s_items, target, Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Contains(
            "not part of the model",
            Assert.Single(report.Errors)
                .Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task ImportAsync_MatchOnAnotherKeyWithoutUseUniqueKey_FailsBeforeWriting()
    {
        // Arrange
        await using var sqlite = await OpenAsync<ItemContext>();
        await using var context = new ItemContext(Options<ItemContext>(sqlite));
        var target = Upsert(
            context,
            TabularMatch
                .For<ItemDto, Item>(s_items)
                .Part(dto => dto.Code, item => item.Code)
                .Build());

        // Act
        var report = await s_csv.ImportAsync(TestInput.Utf8("1,c1,First"), s_items, target, Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Contains(
            "primary key",
            Assert.Single(report.Errors)
                .Message,
            StringComparison.Ordinal);

        Assert.Empty(await CodesAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_UseUniqueKeyOnAPropertyWithoutUniqueIndex_FailsBeforeWriting()
    {
        // Arrange
        await using var sqlite = await OpenAsync<ItemContext>();
        await using var context = new ItemContext(Options<ItemContext>(sqlite));
        var target = Upsert(
            context,
            TabularMatch
                .For<ItemDto, Item>(s_items)
                .Part(dto => dto.Name, item => item.Name)
                .UseUniqueKey()
                .Build());

        // Act
        var report = await s_csv.ImportAsync(TestInput.Utf8("1,c1,First"), s_items, target, Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Contains(
            "unique key",
            Assert.Single(report.Errors)
                .Message,
            StringComparison.Ordinal);

        Assert.Empty(await CodesAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_DefaultComparerAndCandidateFoundByTheCaseInsensitiveCollation_IsNotFound()
    {
        // Arrange
        await using var sqlite = await OpenAsync<ItemContext>();
        await SeedAsync(
            sqlite,
            new Item
            {
                Number = 1,
                Code = "ABC",
                Name = "Stored",
            });

        await using var context = new ItemContext(Options<ItemContext>(sqlite));
        var lookup = TabularDatabase
            .ForContext(context)
            .PrepareLookup(set: items => items.Items, match: CodeMatch());

        // Act
        var report = await s_csv.ImportAsync(TestInput.Utf8("1,abc,Row"), s_items, lookup, s_partial, Token);

        // Assert
        Assert.Equal(
            TabularErrorCodes.Lookup.NotFound,
            Assert.Single(report.Errors)
                .Code);
    }

    [Fact]
    public async Task ImportAsync_CaseInsensitiveComparerAndCandidateFoundByTheCollation_FindsTheRecord()
    {
        // Arrange
        await using var sqlite = await OpenAsync<ItemContext>();
        await SeedAsync(
            sqlite,
            new Item
            {
                Number = 1,
                Code = "ABC",
                Name = "Stored",
            });

        await using var context = new ItemContext(Options<ItemContext>(sqlite));
        var lookup = TabularDatabase
            .ForContext(context)
            .PrepareLookup(set: items => items.Items, match: CodeMatch(StringComparer.OrdinalIgnoreCase));

        // Act
        var report = await s_csv.ImportAsync(TestInput.Utf8("1,abc,Row"), s_items, lookup, s_partial, Token);

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 0), (report.Status, report.Errors.Count));
    }

    [Fact]
    public async Task ImportAsync_DatabaseHoldsTwoRecordsForTheDeclaredUniqueKey_FailsAsNotUnique()
    {
        // Arrange
        await using var sqlite = await OpenAsync<LooseItemContext>();
        await using (var loose = new LooseItemContext(Options<LooseItemContext>(sqlite)))
        {
            loose.Items.AddRange(
                new Item
                {
                    Number = 1,
                    Code = "c1",
                    Name = "First",
                },
                new Item
                {
                    Number = 2,
                    Code = "c1",
                    Name = "Second",
                });

            await loose.SaveChangesAsync(Token);
        }

        await using var context = new ItemContext(Options<ItemContext>(sqlite));
        var lookup = TabularDatabase
            .ForContext(context)
            .PrepareLookup(set: items => items.Items, match: CodeMatch());

        // Act
        var report = await s_csv.ImportAsync(TestInput.Utf8("3,c1,Row"), s_items, lookup, s_partial, Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Lookup.NotUnique),
            (report.Status, report.FatalError?.Code));
    }

    [Fact]
    public void WithOptions_LookupWithoutOptions_ThrowsForTheOptions()
    {
        // Arrange
        var lookup = TabularDatabase
            .ForFactory(new ItemFactory())
            .PrepareLookup(set: items => items.Items, match: CodeMatch());

        // Act
        var exception = Record.Exception(() => lookup.WithOptions(null!));

        // Assert
        Assert.Equal(
            "options",
            Assert.IsType<ArgumentNullException>(exception)
                .ParamName);
    }

    [Fact]
    public async Task WithOptions_LookupWithGroupSizeOne_CommitsEveryFoundRowOnItsOwn()
    {
        // Arrange
        await using var sqlite = await OpenAsync<ItemContext>();
        await SeedAsync(
            sqlite,
            new Item
            {
                Number = 1,
                Code = "c1",
                Name = "Stored",
            });

        var commits = new CommitCounter();
        await using var counted = new ItemContext(
            new DbContextOptionsBuilder<ItemContext>()
                .UseSqlite(sqlite.Connection)
                .AddInterceptors(commits)
                .Options);

        var lookup = TabularDatabase
            .ForContext(counted)
            .PrepareLookup(set: items => items.Items, match: CodeMatch())
            .WithOptions(new TabularWriteOptions { CommitGroupSize = 1 });

        // Act
        var report = await s_csv.ImportAsync(
            TestInput.Utf8("1,c1,A\n2,c1,B\n3,c1,C"),
            s_items,
            lookup,
            s_partial,
            Token);

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 3), (report.Status, commits.Count));
    }

    private static TabularMatch<ItemDto, Item> CodeMatch(
        IEqualityComparer<string?>? comparer = null
    ) => TabularMatch
        .For<ItemDto, Item>(s_items)
        .Part(dto => dto.Code, item => item.Code, comparer)
        .UseUniqueKey()
        .Build();

    private static TabularWriteTarget<ItemDto, Item> Upsert(
        ItemContext context,
        TabularMatch<ItemDto, Item> match
    ) => TabularDatabase
        .ForContext(context)
        .PrepareUpsert(
            set: items => items.Items,
            match: match,
            create: Item.From,
            update: (item, dto) => item.Name = dto.Name);

    private static async Task<SqliteFile> OpenAsync<TContext>()
        where TContext : DbContext
    {
        var sqlite = await SqliteFile.OpenAsync(Token);
        await using var context = (TContext)Activator.CreateInstance(typeof(TContext), Options<TContext>(sqlite))!;
        await context.Database.EnsureCreatedAsync(Token);

        return sqlite;
    }

    private static DbContextOptions<TContext> Options<TContext>(
        SqliteFile sqlite
    )
        where TContext : DbContext => new DbContextOptionsBuilder<TContext>().UseSqlite(sqlite.Connection)
        .Options;

    private static async Task SeedAsync(
        SqliteFile sqlite,
        params Item[] items
    )
    {
        await using var context = new ItemContext(Options<ItemContext>(sqlite));
        context.Items.AddRange(items);
        await context.SaveChangesAsync(Token);
    }

    private static async Task<List<string?>> CodesAsync(
        SqliteFile sqlite
    )
    {
        await using var context = new ItemContext(Options<ItemContext>(sqlite));

        return await context
            .Items
            .OrderBy(item => item.Number)
            .Select(item => item.Code)
            .ToListAsync(Token);
    }

    private static async Task<List<string>> ItemsAsync(
        SqliteFile sqlite
    )
    {
        await using var context = new ItemContext(Options<ItemContext>(sqlite));
        var items = await context
            .Items
            .OrderBy(item => item.Number)
            .ToListAsync(Token);

        return [.. items.Select(item => $"{item.Number}:{item.Code}:{item.Name}")];
    }

    private static void Configure(
        ModelBuilder modelBuilder,
        bool uniqueCode
    )
    {
        var items = modelBuilder.Entity<Item>();
        items.ToTable("Items");
        items.HasKey(item => item.Number);
        items
            .Property(item => item.Number)
            .ValueGeneratedNever();

        items
            .Property(item => item.Code)
            .UseCollation("NOCASE");

        if (uniqueCode)
        {
            items
                .HasIndex(item => item.Code)
                .IsUnique();
        }
    }

    /// <summary>Counts the committed transactions of the context.</summary>
    private sealed class CommitCounter : DbTransactionInterceptor
    {
        public int Count { get; private set; }

        public override Task TransactionCommittedAsync(
            DbTransaction transaction,
            TransactionEndEventData eventData,
            CancellationToken cancellationToken = default
        )
        {
            Count++;

            return Task.CompletedTask;
        }
    }

    /// <summary>A comparer that fails at its first use, like a faulty comparer of the application.</summary>
    private sealed class ThrowingComparer : IEqualityComparer<string?>
    {
        public bool Equals(
            string? x,
            string? y
        ) => throw new InvalidOperationException("The comparer failed.");

        public int GetHashCode(
            string obj
        ) => throw new InvalidOperationException("The comparer failed.");
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    private sealed record ItemDto(
        int Number,
        string? Code,
        string Name
    );

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    private sealed class Item
    {
        public int Number { get; init; }

        public string? Code { get; init; }

        public string Name { get; set; } = string.Empty;

        public static Item From(
            ItemDto dto
        ) => new()
        {
            Number = dto.Number,
            Code = dto.Code,
            Name = dto.Name,
        };
    }

    /// <summary>An entity type the item contexts do not map.</summary>
    private sealed class Stray;

    /// <summary>Items with a case-insensitive unique code.</summary>
    private sealed class ItemContext : DbContext
    {
        public ItemContext(
            DbContextOptions<ItemContext> options
        ) : base(options) { }

        public DbSet<Item> Items => Set<Item>();

        protected override void OnModelCreating(
            ModelBuilder modelBuilder
        ) => Configure(modelBuilder, uniqueCode: true);
    }

    /// <summary>The same table without the unique index, as a database that does not enforce the declared key.</summary>
    private sealed class LooseItemContext : DbContext
    {
        public LooseItemContext(
            DbContextOptions<LooseItemContext> options
        ) : base(options) { }

        public DbSet<Item> Items => Set<Item>();

        protected override void OnModelCreating(
            ModelBuilder modelBuilder
        ) => Configure(modelBuilder, uniqueCode: false);
    }

    /// <summary>Creates contexts that are never opened; the target is only described.</summary>
    private sealed class ItemFactory : IDbContextFactory<ItemContext>
    {
        public ItemContext CreateDbContext() => new(
            new DbContextOptionsBuilder<ItemContext>().UseSqlite("DataSource=:memory:")
                .Options);
    }
}
