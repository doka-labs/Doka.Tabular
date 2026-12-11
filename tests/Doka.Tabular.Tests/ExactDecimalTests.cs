using System.Numerics;

namespace Doka.Tabular.Tests;

/// <summary>Digit counts of numbers beyond 64 bits, where the count starts from a floating-point estimate.</summary>
public sealed class ExactDecimalTests
{
    [Theory]
    [InlineData(20)]
    [InlineData(30)]
    [InlineData(100)]
    [InlineData(300)]
    public void DigitCount_PowerOfTenBeyondSixtyFourBits_HasOneDigitMoreThanItsExponent(
        int exponent
    )
    {
        // Act
        var count = ExactDecimal.DigitCount(BigInteger.Pow(10, exponent));

        // Assert
        Assert.Equal(exponent + 1, count);
    }

    [Theory]
    [InlineData(20)]
    [InlineData(30)]
    [InlineData(100)]
    [InlineData(300)]
    public void DigitCount_LargestNumberBelowAPowerOfTenBeyondSixtyFourBits_HasAsManyDigitsAsTheExponent(
        int exponent
    )
    {
        // Act
        // WHY: For some n the logarithm of 10^n - 1 rounds to n in double precision, as for n = 20, so the estimate
        // is one digit too high.
        var count = ExactDecimal.DigitCount(BigInteger.Pow(10, exponent) - 1);

        // Assert
        Assert.Equal(exponent, count);
    }
}
