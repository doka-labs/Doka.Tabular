using Xunit;

namespace Doka.Tabular.EntityFrameworkCore.Tests;

/// <summary>A journal scope is a text of 1 to 256 characters without control characters, compared ordinally.</summary>
public sealed class JournalScopeTests
{
    [Fact]
    public void Create_TwoHundredFiftySixCharacters_KeepsTheText()
    {
        // Arrange
        var value = new string('s', 256);

        // Act
        var scope = JournalScope.Create(value);

        // Assert
        Assert.Equal(value, scope.ToString());
    }

    [Fact]
    public void Create_TwoHundredFiftySevenCharacters_ThrowsForTheValue()
    {
        // Act
        var exception = Record.Exception(() => JournalScope.Create(new string('s', 257)));

        // Assert
        Assert.Equal(
            "value",
            Assert.IsType<ArgumentException>(exception)
                .ParamName);
    }

    [Theory]
    [InlineData("tenant\n42")]
    [InlineData("tenant\t42")]
    [InlineData("tenant\u0000")]
    public void Create_ControlCharacter_ThrowsForTheValue(
        string value
    )
    {
        // Act
        var exception = Record.Exception(() => JournalScope.Create(value));

        // Assert
        Assert.Equal(
            "value",
            Assert.IsType<ArgumentException>(exception)
                .ParamName);
    }

    [Fact]
    public void Equals_SameTextAsObject_IsEqualWithTheSameHashCode()
    {
        // Arrange
        var scope = JournalScope.Create("tenant-42/users");
        object same = JournalScope.Create("tenant-42/users");

        // Act
        var equal = (scope.Equals(same), scope == (JournalScope)same, scope != (JournalScope)same);

        // Assert
        Assert.Equal((true, true, false), equal);
        Assert.Equal(scope.GetHashCode(), same.GetHashCode());
    }

    [Fact]
    public void Equals_TextInOtherCase_IsNotEqual()
    {
        // Arrange
        var scope = JournalScope.Create("users");
        object upper = JournalScope.Create("Users");

        // Act
        var equal = (scope.Equals(upper), scope == (JournalScope)upper, scope != (JournalScope)upper);

        // Assert
        Assert.Equal((false, false, true), equal);
    }

    [Fact]
    public void Equals_NoScopeOrOtherType_IsNotEqual()
    {
        // Arrange
        var scope = JournalScope.Create("users");
        JournalScope? none = null;
        object text = "users";

        // Act
        var equal = (scope.Equals(none), scope.Equals(text), scope == none, scope != none);

        // Assert
        Assert.Equal((false, false, false, true), equal);
    }
}
