namespace Doka.Tabular.Tests;

/// <summary>
/// The exception of an invalid configuration carries its errors, and its message names the first; it needs at least
/// one error.
/// </summary>
public sealed class ConfigurationExceptionTests
{
    [Fact]
    public void Constructor_OneError_KeepsItAndNamesItInTheMessage()
    {
        // Arrange
        TabularError[] errors = [TabularError.Configuration("The first problem.")];

        // Act
        var exception = new TabularConfigurationException(errors);

        // Assert
        Assert.Same(errors, exception.Errors);
        Assert.Equal("The configuration is invalid: The first problem.", exception.Message);
    }

    [Fact]
    public void Constructor_SeveralErrors_CountsThemAndNamesTheFirstInTheMessage()
    {
        // Arrange
        TabularError[] errors =
        [
            TabularError.Configuration("The first problem."),
            TabularError.Configuration("The second problem."),
        ];

        // Act
        var exception = new TabularConfigurationException(errors);

        // Assert
        Assert.Same(errors, exception.Errors);
        Assert.Equal("The configuration is invalid (2 errors). First: The first problem.", exception.Message);
    }

    [Fact]
    public void Constructor_EmptyErrors_ThrowsArgumentExceptionForErrors()
    {
        // Arrange
        TabularError[] errors = [];

        // Act
        var exception = Record.Exception(() => new TabularConfigurationException(errors));

        // Assert
        var argument = Assert.IsType<ArgumentException>(exception);
        Assert.Equal("errors", argument.ParamName);
        Assert.StartsWith("At least one error is required.", argument.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Constructor_NullErrors_ThrowsArgumentNullExceptionForErrors()
    {
        // Arrange
        IReadOnlyList<TabularError> errors = null!;

        // Act
        var exception = Record.Exception(() => new TabularConfigurationException(errors));

        // Assert
        Assert.Equal(
            "errors",
            Assert.IsType<ArgumentNullException>(exception)
                .ParamName);
    }
}
