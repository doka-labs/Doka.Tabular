using System.Linq;
using Doka.Tabular.Csv;
using Doka.Tabular.Testing;
using JetBrains.Annotations;
using Xunit;

namespace Doka.Tabular.EntityFrameworkCore.Tests;

/// <summary>
/// A rejected row resets the EF state of the entities it changed in a borrowed context: owned objects it replaced
/// and owned members it removed come back, so a later save does not write them; a reset that fails ends the import.
/// </summary>
public sealed class RowRestoreTests
{
    private const string Rejected = "REJECTED";

    private static readonly CsvFormat s_csv = new(new CsvFormatOptions());

    private static readonly CsvImportOptions s_partial = new() { Strategy = ImportStrategy.Partial };

    private static readonly TabularMap<HolderDto> s_holders = TabularMap
        .For<HolderDto>()
        .Column(x => x.Number, index: 0)
        .Column(x => x.Name, index: 1)
        .Build();

    private static readonly TabularErrorCode s_rejectedCode = TabularErrorCode.Create("holder.rejected");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ImportAsync_RejectedRowWhoseEntityRefusesTheReset_FailsWithAContextRestoreError()
    {
        // Arrange
        await using var sqlite = await SeededAsync();
        await using var context = await BorrowedAsync(sqlite);
        var target = Target(
            context,
            (holder, dto) =>
            {
                holder.Name = dto.Name;
                holder.Locked = dto.Name == Rejected;
            });

        // Act
        var report = await s_csv.ImportAsync(Input(), s_holders, target, s_partial, Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Persistence.ContextRestoreFailed),
            (report.Status, report.FatalError?.Code));

        Assert.Equal(["1:old:old:a|b", "2:old:old:"], await HoldersAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_RejectedRowWhoseEntityAcceptsTheReset_KeepsTheStoredValuesAndGoesOn()
    {
        // Arrange
        await using var sqlite = await SeededAsync();
        await using var context = await BorrowedAsync(sqlite);
        var target = Target(context, (holder, dto) => holder.Name = dto.Name);

        // Act
        var report = await s_csv.ImportAsync(Input(), s_holders, target, s_partial, Token);

        // Assert
        Assert.Equal(
            (ReportStatus.CompletedWithErrors, s_rejectedCode),
            (report.Status, Assert.Single(report.Errors)
                .Code));

        Assert.Equal(["1:old:old:a|b", "2:two:old:"], await HoldersAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_RejectedRowThatReplacedAnOwnedObject_KeepsTheFormerObjectForLaterSaves()
    {
        // Arrange
        await using var sqlite = await SeededAsync();
        await using var context = await BorrowedAsync(sqlite);
        var target = Target(context, (holder, dto) => holder.Detail = new Detail { Note = dto.Name });

        // Act
        var report = await s_csv.ImportAsync(Input(), s_holders, target, s_partial, Token);

        // Assert
        Assert.Equal((1L, 1L), (report.RowsImported, report.RowsRejected));
        Assert.Equal(["1:old:old:a|b", "2:old:two:"], await HoldersAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_RejectedRowThatRemovedAnOwnedMember_KeepsTheMemberForLaterSaves()
    {
        // Arrange
        await using var sqlite = await SeededAsync();
        await using var context = await BorrowedAsync(sqlite);
        var target = Target(
            context,
            (holder, dto) =>
            {
                holder.Labels.RemoveAll(label => label.Name == "a");
                holder.Labels.Add(new Label { Name = dto.Name });
            });

        // Act
        var report = await s_csv.ImportAsync(Input(), s_holders, target, s_partial, Token);

        // Assert
        Assert.Equal((1L, 1L), (report.RowsImported, report.RowsRejected));
        Assert.Equal(["1:old:old:a|b", "2:old:old:two"], await HoldersAsync(sqlite));
    }

    /// <summary>A rejected update of holder 1, then a change of holder 2.</summary>
    private static MemoryStream Input() => TestInput.Utf8($"1,{Rejected}\n2,two");

    /// <summary>An upsert by number into the borrowed context; the update rejects the row after <paramref name="change" />.</summary>
    private static TabularWriteTarget<HolderDto, Holder> Target(
        HolderContext context,
        Action<Holder, HolderDto> change
    ) => TabularDatabase
        .ForContext(context)
        .PrepareUpsert<HolderDto, Holder>(
            set: holders => holders.Holders,
            match: TabularMatch
                .For<HolderDto, Holder>(s_holders)
                .Part(dto => dto.Number, holder => holder.Number)
                .Build(),
            create: dto => new Holder
            {
                Number = dto.Number,
                Name = dto.Name,
            },
            update: (holder, dto) =>
            {
                change(holder, dto);
                if (dto.Name == Rejected)
                {
                    throw new RejectedHolderException();
                }
            },
            errors: errors => errors.Expect<RejectedHolderException>(s_rejectedCode));

    /// <summary>Holder 1 with labels a and b, holder 2 without labels; both named and noted old.</summary>
    private static async Task<SqliteFile> SeededAsync()
    {
        var sqlite = await SqliteFile.OpenAsync(Token);
        await using var context = new HolderContext(Options(sqlite));
        await context.Database.EnsureCreatedAsync(Token);
        var first = new Holder
        {
            Number = 1,
            Name = "old",
        };

        first.Labels.AddRange([new Label { Name = "a" }, new Label { Name = "b" }]);
        context.Holders.AddRange(
            first,
            new Holder
            {
                Number = 2,
                Name = "old",
            });

        await context.SaveChangesAsync(Token);

        return sqlite;
    }

    /// <summary>A context that tracks the holders before the import, as the context of an application does.</summary>
    private static async Task<HolderContext> BorrowedAsync(
        SqliteFile sqlite
    )
    {
        var context = new HolderContext(Options(sqlite));
        await context.Holders.LoadAsync(Token);

        return context;
    }

    private static DbContextOptions<HolderContext> Options(
        SqliteFile sqlite
    ) => new DbContextOptionsBuilder<HolderContext>().UseSqlite(sqlite.Connection)
        .Options;

    private static async Task<List<string>> HoldersAsync(
        SqliteFile sqlite
    )
    {
        await using var context = new HolderContext(Options(sqlite));
        var holders = await context
            .Holders
            .OrderBy(holder => holder.Number)
            .ToListAsync(Token);

        return
        [
            .. holders.Select(holder => string.Join(
                ":",
                holder.Number,
                holder.Name,
                holder.Detail.Note,
                string.Join(
                    "|",
                    holder
                        .Labels
                        .Select(label => label.Name)
                        .Order(StringComparer.Ordinal)))),
        ];
    }

    private sealed class RejectedHolderException : Exception;

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    private sealed record HolderDto(
        int Number,
        string Name
    );

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    private sealed class Holder
    {
        public int Number { get; init; }

        // WHY: The model reads and writes the name through the property, so a locked holder refuses every reset.
        public string Name
        {
            get;
            set => field = Locked
                ? throw new InvalidOperationException("The holder is locked.")
                : value;
        } = string.Empty;

        public bool Locked { get; set; }

        public Detail Detail { get; set; } = new() { Note = "old" };

        public List<Label> Labels { get; init; } = [];
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    private sealed class Detail
    {
        public string Note { get; init; } = string.Empty;
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    private sealed class Label
    {
        public string Name { get; init; } = string.Empty;
    }

    private sealed class HolderContext : DbContext
    {
        public HolderContext(
            DbContextOptions<HolderContext> options
        ) : base(options) { }

        public DbSet<Holder> Holders => Set<Holder>();

        protected override void OnModelCreating(
            ModelBuilder modelBuilder
        )
        {
            var holders = modelBuilder.Entity<Holder>();
            holders.HasKey(holder => holder.Number);
            holders
                .Property(holder => holder.Number)
                .ValueGeneratedNever();

            holders
                .Property(holder => holder.Name)
                .UsePropertyAccessMode(PropertyAccessMode.Property);

            holders.Ignore(holder => holder.Locked);
            holders.OwnsOne(holder => holder.Detail);

            // WHY: SQLite generates values only for a single-column integer key, not for the default composite key.
            holders.OwnsMany(
                holder => holder.Labels,
                labels =>
                {
                    labels.Property<int>("Id");
                    labels.HasKey("Id");
                });
        }
    }
}
