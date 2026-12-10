using System.Linq;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace Doka.Tabular.EntityFrameworkCore.Tests;

/// <summary>
/// Journals are registered through the context options or in the model; a repeated registration must agree with the
/// first, and table prefixes stay valid identifiers on every engine.
/// </summary>
public sealed class JournalRegistrationTests
{
    private const string DefaultImportLog = "DokaTabular.default.ImportLog";
    private const string DefaultExportLog = "DokaTabular.default.ExportLog";

    [Fact]
    public void UseTabularJournal_BothDirectionsDisabled_ThrowsForTheConfiguration()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<JournalOnlyContext>();

        // Act
        var exception = Record.Exception(() => options.UseTabularJournal(settings =>
        {
            settings.ImportEnabled = false;
            settings.ExportEnabled = false;
        }));

        // Assert
        Assert.Equal(
            "configure",
            Assert.IsType<ArgumentException>(exception)
                .ParamName);
    }

    [Theory]
    [InlineData("Tabular-")]
    [InlineData("Tabular.")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456")]
    public void UseTabularJournal_InvalidTablePrefix_ThrowsForThePrefix(
        string prefix
    )
    {
        // Arrange
        var options = new DbContextOptionsBuilder<JournalOnlyContext>();

        // Act
        var exception = Record.Exception(() => options.UseTabularJournal(settings => settings.TablePrefix = prefix));

        // Assert
        Assert.Equal(
            "prefix",
            Assert.IsType<ArgumentException>(exception)
                .ParamName);
    }

    [Fact]
    public void UseTabularJournal_ThirtyTwoCharacterPrefix_NamesTheTables()
    {
        // Arrange
        const string prefix = "ABCDEFGHIJKLMNOPQRSTUVWXYZ_01234";
        using var context = new JournalOnlyContext(
            new DbContextOptionsBuilder<JournalOnlyContext>()
                .UseSqlite("DataSource=:memory:")
                .UseTabularJournal(settings => settings.TablePrefix = prefix)
                .Options);

        // Act
        var table = context
            .Model
            .FindEntityType(DefaultImportLog)
            ?.GetTableName();

        // Assert
        Assert.Equal(prefix + "ImportLogs", table);
    }

    [Theory]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public void UseTabularJournal_SecondRegistrationWithOtherDirectionsOrScopeComparison_Throws(
        bool import,
        bool export,
        bool ignoreCase
    )
    {
        // Arrange
        var options = new DbContextOptionsBuilder<JournalOnlyContext>().UseTabularJournal();

        // Act
        var exception = Record.Exception(() => options.UseTabularJournal(settings =>
        {
            settings.ImportEnabled = import;
            settings.ExportEnabled = export;
            settings.IgnoreImportScopeCase = ignoreCase;
        }));

        // Assert
        Assert.IsType<InvalidOperationException>(exception);
    }

    [Fact]
    public void UseTabularJournal_ImportOnly_AddsTheImportTablesButNoExportLog()
    {
        // Arrange
        using var context = Context(settings => settings.ExportEnabled = false);

        // Act
        var model = context.Model;

        // Assert
        Assert.NotNull(model.FindEntityType(DefaultImportLog));
        Assert.Null(model.FindEntityType(DefaultExportLog));
    }

    [Fact]
    public void UseTabularJournal_ExportOnly_AddsTheExportLogButNoImportTables()
    {
        // Arrange
        using var context = Context(settings => settings.ImportEnabled = false);

        // Act
        var model = context.Model;

        // Assert
        Assert.NotNull(model.FindEntityType(DefaultExportLog));
        Assert.Null(model.FindEntityType(DefaultImportLog));
    }

    [Fact]
    public void UseTabularJournal_ContextInitialization_NamesTheJournalInTheLoggedOptions()
    {
        // Arrange
        List<string> messages = [];
        using var context = new JournalOnlyContext(
            new DbContextOptionsBuilder<JournalOnlyContext>()
                .UseSqlite("DataSource=:memory:")
                .UseTabularJournal()
                .LogTo(messages.Add, [CoreEventId.ContextInitialized])
                .Options);

        // Act
        _ = context.Model;

        // Assert
        Assert.Contains(messages, message => message.Contains("using Tabular journal", StringComparison.Ordinal));
    }

    [Fact]
    public void AddTabularExportJournal_NamedJournal_MapsTheExportLogToThePrefixedTable()
    {
        // Arrange
        var modelBuilder = new ModelBuilder();

        // Act
        modelBuilder.AddTabularExportJournal(JournalName.Create("Reports"), tables => tables.TablePrefix = "Reports_");

        // Assert
        Assert.Equal(
            "Reports_ExportLogs",
            modelBuilder
                .Model
                .FindEntityType("DokaTabular.reports.ExportLog")
                ?.GetTableName());
    }

    [Fact]
    public void AddTabularExportJournal_SameRegistrationTwice_KeepsOneExportLog()
    {
        // Arrange
        var modelBuilder = new ModelBuilder();
        modelBuilder.AddTabularExportJournal(JournalName.Create("reports"));

        // Act
        var exception = Record.Exception(() => modelBuilder.AddTabularExportJournal(JournalName.Create("REPORTS")));

        // Assert
        Assert.Null(exception);
        Assert.Single(modelBuilder.Model.GetEntityTypes());
    }

    [Fact]
    public void AddTabularExportJournal_SameNameWithOtherPrefix_Throws()
    {
        // Arrange
        var modelBuilder = new ModelBuilder();
        modelBuilder.AddTabularExportJournal(JournalName.Create("reports"), tables => tables.TablePrefix = "First_");

        // Act
        var exception = Record.Exception(() => modelBuilder.AddTabularExportJournal(
            JournalName.Create("reports"),
            tables => tables.TablePrefix = "Second_"));

        // Assert
        Assert.Contains(
            "First_ExportLogs",
            Assert.IsType<InvalidOperationException>(exception)
                .Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void AddTabularExportJournal_InvalidPrefix_ThrowsForThePrefix()
    {
        // Arrange
        var modelBuilder = new ModelBuilder();

        // Act
        var exception = Record.Exception(() => modelBuilder.AddTabularExportJournal(
            JournalName.Create("reports"),
            tables => tables.TablePrefix = "Reports-"));

        // Assert
        Assert.Equal(
            "prefix",
            Assert.IsType<ArgumentException>(exception)
                .ParamName);

        Assert.Empty(modelBuilder.Model.GetEntityTypes());
    }

    [Fact]
    public void AddTabularImportJournal_SameRegistrationTwice_KeepsOneLogAndClaim()
    {
        // Arrange
        var modelBuilder = new ModelBuilder();
        modelBuilder.AddTabularImportJournal(
            JournalName.Create("users"),
            tables => tables.IgnoreImportScopeCase = true);

        // Act
        var exception = Record.Exception(() => modelBuilder.AddTabularImportJournal(
            JournalName.Create("users"),
            tables => tables.IgnoreImportScopeCase = true));

        // Assert
        Assert.Null(exception);
        Assert.Equal(
            ["DokaTabular.users.ImportClaim", "DokaTabular.users.ImportLog"],
            modelBuilder
                .Model
                .GetEntityTypes()
                .Select(entity => entity.Name)
                .Order(StringComparer.Ordinal));
    }

    [Fact]
    public void AddTabularImportJournal_SameNameWithOtherScopeComparison_Throws()
    {
        // Arrange
        var modelBuilder = new ModelBuilder();
        modelBuilder.AddTabularImportJournal(JournalName.Create("users"));

        // Act
        var exception = Record.Exception(() => modelBuilder.AddTabularImportJournal(
            JournalName.Create("users"),
            tables => tables.IgnoreImportScopeCase = true));

        // Assert
        Assert.Contains(
            "scope comparison",
            Assert.IsType<InvalidOperationException>(exception)
                .Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void AddTabularImportJournal_SameNameWithOtherPrefix_Throws()
    {
        // Arrange
        var modelBuilder = new ModelBuilder();
        modelBuilder.AddTabularImportJournal(JournalName.Create("users"), tables => tables.TablePrefix = "First_");

        // Act
        var exception = Record.Exception(() => modelBuilder.AddTabularImportJournal(
            JournalName.Create("users"),
            tables => tables.TablePrefix = "Second_"));

        // Assert
        Assert.Contains(
            "First_ImportLogs",
            Assert.IsType<InvalidOperationException>(exception)
                .Message,
            StringComparison.Ordinal);
    }

    private static JournalOnlyContext Context(
        Action<TabularJournalSettings> configure
    ) => new(
        new DbContextOptionsBuilder<JournalOnlyContext>()
            .UseSqlite("DataSource=:memory:")
            .UseTabularJournal(configure)
            .Options);

    /// <summary>A context whose model holds only what the journal options add.</summary>
    private sealed class JournalOnlyContext : DbContext
    {
        public JournalOnlyContext(
            DbContextOptions<JournalOnlyContext> options
        ) : base(options) { }
    }
}
