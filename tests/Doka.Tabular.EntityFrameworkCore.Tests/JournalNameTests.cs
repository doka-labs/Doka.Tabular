using Xunit;

namespace Doka.Tabular.EntityFrameworkCore.Tests;

/// <summary>A journal name is a short ASCII identifier compared without case; <c>default</c> is reserved.</summary>
public sealed class JournalNameTests
{
    [Theory]
    [InlineData("a")]
    [InlineData("user-imports_2")]
    public void Create_AsciiLettersDigitsHyphensAndUnderscores_KeepsTheName(
        string value
    )
    {
        // Act
        var name = JournalName.Create(value);

        // Assert
        Assert.Equal(value, name.Value);
    }

    [Fact]
    public void Create_SixtyFourCharacters_IsAccepted()
    {
        // Arrange
        var value = new string('a', 64);

        // Act
        var name = JournalName.Create(value);

        // Assert
        Assert.Equal(value, name.ToString());
    }

    [Theory]
    [InlineData("user imports")]
    [InlineData("users.import")]
    [InlineData("benutzer\u00e4")]
    public void Create_OtherCharacter_ThrowsForTheValue(
        string value
    )
    {
        // Act
        var exception = Record.Exception(() => JournalName.Create(value));

        // Assert
        Assert.Equal(
            "value",
            Assert.IsType<ArgumentException>(exception)
                .ParamName);
    }

    [Fact]
    public void Create_SixtyFiveCharacters_ThrowsForTheValue()
    {
        // Act
        var exception = Record.Exception(() => JournalName.Create(new string('a', 65)));

        // Assert
        Assert.Equal(
            "value",
            Assert.IsType<ArgumentException>(exception)
                .ParamName);
    }

    [Theory]
    [InlineData("default")]
    [InlineData("DEFAULT")]
    public void Create_DefaultInAnyCase_ThrowsBecauseTheStandardJournalOwnsIt(
        string value
    )
    {
        // Act
        var exception = Record.Exception(() => JournalName.Create(value));

        // Assert
        Assert.Contains(
            "reserved",
            Assert.IsType<ArgumentException>(exception)
                .Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Equals_SameNameInOtherCase_IsEqualWithTheSameHashCode()
    {
        // Arrange
        var lower = JournalName.Create("users");
        object upper = JournalName.Create("USERS");

        // Act
        var equal = lower.Equals(upper);

        // Assert
        Assert.True(equal);
        Assert.Equal(lower.GetHashCode(), upper.GetHashCode());
    }

    [Fact]
    public void Equals_OtherNameOrNoName_IsNotEqual()
    {
        // Arrange
        var users = JournalName.Create("users");
        JournalName? none = null;
        object text = "users";

        // Act
        var equal = (users.Equals(JournalName.Create("orders")), users.Equals(none), users.Equals(text));

        // Assert
        Assert.Equal((false, false, false), equal);
    }
}
