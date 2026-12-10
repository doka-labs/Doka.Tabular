namespace Doka.Tabular.Excel.Tests;

/// <summary>The naming rules of Excel table objects and the case-insensitive identity of a table name.</summary>
public sealed class ExcelTableNameTests
{
    public static TheoryData<string> ValidNames
        => ["Daten", "_Daten", @"\Daten", "Daten.2024_1", "Ölpreise", new string('a', 255)];

    public static TheoryData<string> InvalidNames =>
    [
        "", new string('a', 256), "1Daten", "Da ten", "Daten-1", "A1", "xfd1048576", "R1C1", "RC", "R", "c", "r2",
    ];

    [Theory]
    [MemberData(nameof(ValidNames))]
    public void Create_NameWithinTheExcelRules_IsKeptUnchanged(
        string name
    )
    {
        // Act
        var tableName = ExcelTableName.Create(name);

        // Assert
        Assert.Equal((name, name), (tableName.Value, tableName.ToString()));
    }

    [Theory]
    [MemberData(nameof(InvalidNames))]
    public void Create_NameAgainstTheExcelRules_IsRejected(
        string name
    )
    {
        // Act
        var exception = Record.Exception(() => ExcelTableName.Create(name));

        // Assert
        Assert.Equal(
            "value",
            Assert.IsType<ArgumentException>(exception)
                .ParamName);
    }

    [Fact]
    public void Equals_SameNameInAnotherCase_IsEqualWithTheSameHashCode()
    {
        // Arrange
        var name = ExcelTableName.Create("Daten");
        object other = ExcelTableName.Create("DATEN");

        // Act
        var equal = name.Equals(other);

        // Assert
        Assert.True(equal);
        Assert.Equal(name.GetHashCode(), other.GetHashCode());
    }

    [Fact]
    public void Equals_OtherNameNullOrOtherType_IsNotEqual()
    {
        // Arrange
        var name = ExcelTableName.Create("Daten");
        object sameText = "Daten";

        // Act
        var other = name.Equals(ExcelTableName.Create("Daten2"));
        var text = name.Equals(sameText);
        var none = name.Equals(null);

        // Assert
        Assert.Equal((false, false, false), (other, text, none));
    }
}
