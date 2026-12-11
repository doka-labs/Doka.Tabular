// WHY: Keys and indexes on properties nested in a complex type exist from EF Core 11 on; EF Core 10 rejects them
// while it builds the model, so the cases compile and run only for net11.0.
// https://learn.microsoft.com/ef/core/what-is-new/ef-core-11.0/whatsnew#complex-types-keys-indexes

#if NET11_0_OR_GREATER
using Doka.Tabular.Csv;
using Doka.Tabular.Testing;
using JetBrains.Annotations;
using Xunit;

namespace Doka.Tabular.EntityFrameworkCore.Tests;

/// <summary>
/// A unique index over a property of a complex type does not cover a match whose pair has the same name on the
/// entity type; a unique index over the entity property does.
/// </summary>
public sealed class ComplexMemberKeyTests
{
    private static readonly CsvFormat s_csv = new(new CsvFormatOptions());

    private static readonly TabularMap<ParcelDto> s_parcels = TabularMap
        .For<ParcelDto>()
        .Column(x => x.Number, index: 0)
        .Column(x => x.Code, index: 1)
        .Build();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ImportAsync_UniqueIndexOnlyOnTheSameNameInAComplexType_FailsBeforeWriting()
    {
        // Arrange
        await using var sqlite = await SqliteFile.OpenAsync(Token);
        await using var context = new LabelIndexContext(Options<LabelIndexContext>(sqlite));
        await context.Database.EnsureCreatedAsync(Token);

        // Act
        var report = await s_csv.ImportAsync(TestInput.Utf8("1,p1"), s_parcels, Upsert(context), Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Contains(
            "unique key",
            Assert.Single(report.Errors)
                .Message,
            StringComparison.Ordinal);

        Assert.Empty(await context.Parcels.ToListAsync(Token));
    }

    [Fact]
    public async Task ImportAsync_UniqueIndexOnTheEntityPropertyBesideAComplexOne_Writes()
    {
        // Arrange
        await using var sqlite = await SqliteFile.OpenAsync(Token);
        await using var context = new BothIndexesContext(Options<BothIndexesContext>(sqlite));
        await context.Database.EnsureCreatedAsync(Token);

        // Act
        var report = await s_csv.ImportAsync(TestInput.Utf8("1,p1"), s_parcels, Upsert(context), Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(
            "p1",
            Assert.Single(await context.Parcels.ToListAsync(Token))
                .Code);
    }

    private static TabularWriteTarget<ParcelDto, Parcel> Upsert(
        ParcelContext context
    ) => TabularDatabase
        .ForContext(context)
        .PrepareUpsert(
            set: parcels => parcels.Parcels,
            match: TabularMatch
                .For<ParcelDto, Parcel>(s_parcels)
                .Part(dto => dto.Code, parcel => parcel.Code)
                .UseUniqueKey()
                .Build(),
            create: dto => new Parcel
            {
                Number = dto.Number,
                Code = dto.Code,
            },
            update: (_, _) => { });

    private static DbContextOptions<TContext> Options<TContext>(
        SqliteFile sqlite
    )
        where TContext : DbContext => new DbContextOptionsBuilder<TContext>().UseSqlite(sqlite.Connection)
        .Options;

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    private sealed record ParcelDto(
        int Number,
        string Code
    );

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    private sealed class Parcel
    {
        public int Number { get; init; }

        public string Code { get; init; } = string.Empty;

        public Label Label { get; init; } = new();
    }

    /// <summary>A complex type whose property has the name of the entity property the match pairs.</summary>
    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    private sealed class Label
    {
        public string Code { get; init; } = string.Empty;
    }

    /// <summary>Parcels with a unique index on the label code and, in a derived context, on the parcel code.</summary>
    private abstract class ParcelContext : DbContext
    {
        protected ParcelContext(
            DbContextOptions options
        ) : base(options) { }

        public DbSet<Parcel> Parcels => Set<Parcel>();

        protected abstract bool UniqueEntityCode { get; }

        protected override void OnModelCreating(
            ModelBuilder modelBuilder
        )
        {
            var parcels = modelBuilder.Entity<Parcel>();
            parcels.HasKey(parcel => parcel.Number);
            parcels
                .Property(parcel => parcel.Number)
                .ValueGeneratedNever();

            parcels.ComplexProperty(parcel => parcel.Label);
            parcels
                .HasIndex(parcel => parcel.Label.Code)
                .IsUnique();

            if (UniqueEntityCode)
            {
                parcels
                    .HasIndex(parcel => parcel.Code)
                    .IsUnique();
            }
        }
    }

    /// <summary>Only the label code is unique.</summary>
    private sealed class LabelIndexContext : ParcelContext
    {
        public LabelIndexContext(
            DbContextOptions<LabelIndexContext> options
        ) : base(options) { }

        protected override bool UniqueEntityCode => false;
    }

    /// <summary>The label code and the parcel code are unique.</summary>
    private sealed class BothIndexesContext : ParcelContext
    {
        public BothIndexesContext(
            DbContextOptions<BothIndexesContext> options
        ) : base(options) { }

        protected override bool UniqueEntityCode => true;
    }
}
#endif
