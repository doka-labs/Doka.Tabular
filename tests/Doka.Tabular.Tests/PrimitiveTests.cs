using System.Security.Cryptography;

namespace Doka.Tabular.Tests;

/// <summary>Validation, equality, and text of the value types of the public surface.</summary>
public sealed class PrimitiveTests
{
    private static readonly string s_hashText = new('a', 64);

    [Theory]
    [InlineData(63)]
    [InlineData(65)]
    public void Parse_HashOfAnotherLength_ThrowsArgumentException(
        int length
    )
    {
        // Act
        var exception = Record.Exception(() => Sha256Hash.Parse(new string('a', length)));

        // Assert
        Assert.Equal(
            "value",
            Assert.IsType<ArgumentException>(exception)
                .ParamName);
    }

    [Fact]
    public void Parse_HashWithANonHexadecimalCharacter_ThrowsArgumentException()
    {
        // Act
        var exception = Record.Exception(() => Sha256Hash.Parse(new string('a', 63) + "g"));

        // Assert
        Assert.Equal(
            "value",
            Assert.IsType<ArgumentException>(exception)
                .ParamName);
    }

    [Fact]
    public void Parse_SixtyFourHexadecimalCharacters_IsTheHashWithThisText()
    {
        // Act
        var hash = Sha256Hash.Parse(s_hashText);

        // Assert
        Assert.Equal(s_hashText, hash.ToString());
    }

    [Theory]
    [InlineData(31)]
    [InlineData(33)]
    public void FromBytes_DigestOfAnotherLength_ThrowsArgumentException(
        int length
    )
    {
        // Act
        var exception = Record.Exception(() => Sha256Hash.FromBytes(new byte[length]));

        // Assert
        Assert.Equal(
            "digest",
            Assert.IsType<ArgumentException>(exception)
                .ParamName);
    }

    [Fact]
    public void FromBytes_DigestOfTheHashSize_EqualsTheParsedHexadecimalText()
    {
        // Arrange
        var digest = SHA256.HashData("abc"u8);

        // Act
        var hash = Sha256Hash.FromBytes(digest);

        // Assert
        Assert.Equal(Sha256Hash.Parse(Convert.ToHexStringLower(digest)), (object)hash);
    }

    [Fact]
    public void Equals_HashAsObjectOfAnotherType_IsFalse()
    {
        // Arrange
        object text = s_hashText;

        // Act
        var equal = Sha256Hash
            .Parse(s_hashText)
            .Equals(text);

        // Assert
        Assert.False(equal);
    }

    [Fact]
    public void GetHashCode_EqualErrorCodes_FindEachOtherInASet()
    {
        // Arrange
        HashSet<TabularErrorCode> codes = [TabularErrorCode.Create("probe.code")];

        // Act
        var found = codes.Contains(TabularErrorCode.Create("probe.code"));

        // Assert
        Assert.True(found);
    }

    [Fact]
    public void GetHashCode_ErrorCodesThatDifferInCase_AreDistinctInASet()
    {
        // Arrange
        HashSet<TabularErrorCode> codes = [TabularErrorCode.Create("probe.code")];

        // Act
        var found = codes.Contains(TabularErrorCode.Create("probe.Code"));

        // Assert
        Assert.False(found);
    }

    [Fact]
    public void Equals_PropertyPathsWithTheSameText_AreEqualAsObjectsAndInASet()
    {
        // Arrange
        HashSet<object> paths =
        [
            TabularPropertyPath
                .Of("Address")
                .Append("City"),
        ];

        // Act
        var found = paths.Contains(TabularPropertyPath.Of("Address.City"));

        // Assert
        Assert.True(found);
    }

    [Fact]
    public void Equals_PropertyPathsThatDifferInCase_AreNotEqualAsObjects()
    {
        // Act
        var equal = TabularPropertyPath
            .Of("City")
            .Equals((object)TabularPropertyPath.Of("city"));

        // Assert
        Assert.False(equal);
    }

    [Theory]
    [InlineData("Sheet", "SHEET", false)]
    [InlineData("Sheet", "Other", true)]
    public void InequalityOperator_SheetNames_ComparesWithoutCase(
        string left,
        string right,
        bool expected
    )
    {
        // Act
        var different = TabularSheetName.Create(left) != TabularSheetName.Create(right);

        // Assert
        Assert.Equal(expected, different);
    }

    [Fact]
    public void ContentType_UndefinedType_ThrowsArgumentOutOfRangeException()
    {
        // Act
        var exception = Record.Exception(() => ((TabularType)99).ContentType);

        // Assert
        Assert.Equal(
            "type",
            Assert.IsType<ArgumentOutOfRangeException>(exception)
                .ParamName);
    }

    [Fact]
    public void FileExtension_UndefinedType_ThrowsArgumentOutOfRangeException()
    {
        // Act
        var exception = Record.Exception(() => ((TabularType)99).FileExtension);

        // Assert
        Assert.Equal(
            "type",
            Assert.IsType<ArgumentOutOfRangeException>(exception)
                .ParamName);
    }

    [Theory]
    [InlineData(TabularType.Csv, "text/csv", ".csv")]
    [InlineData(TabularType.Excel, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", ".xlsx")]
    public void ContentType_DefinedType_IsItsMimeTypeAndExtension(
        TabularType type,
        string contentType,
        string extension
    )
    {
        // Act
        var described = (type.ContentType, type.FileExtension);

        // Assert
        Assert.Equal((contentType, extension), described);
    }
}
