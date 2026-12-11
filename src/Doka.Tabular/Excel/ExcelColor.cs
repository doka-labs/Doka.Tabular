using System.Text.RegularExpressions;

namespace Doka.Tabular.Excel;

/// <summary>Opaque RGB color such as <c>#3A5A8C</c>.</summary>
[PublicAPI]
public sealed partial class ExcelColor : IEquatable<ExcelColor>
{
    private ExcelColor(
        string hex
    )
    {
        Hex = hex;
    }

    /// <summary>Gets the color as <c>#RRGGBB</c> in upper case.</summary>
    public string Hex { get; }

    internal string Argb => "FF" + Hex[1..];

    /// <inheritdoc />
    public bool Equals(
        ExcelColor? other
    ) => other is not null && string.Equals(Hex, other.Hex, StringComparison.Ordinal);

    /// <summary>Creates a color from <c>#RRGGBB</c>.</summary>
    /// <param name="value">The color text.</param>
    /// <returns>The color.</returns>
    /// <exception cref="ArgumentException">The text is not <c>#RRGGBB</c>.</exception>
    public static ExcelColor Create(
        string value
    )
    {
        ArgumentNullException.ThrowIfNull(value);
        if (!RgbPattern()
            .IsMatch(value))
        {
            throw new ArgumentException("A color is given as #RRGGBB.", nameof(value));
        }

        return new ExcelColor(value.ToUpperInvariant());
    }

    /// <inheritdoc />
    public override bool Equals(
        object? obj
    ) => obj is ExcelColor other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Hex);

    /// <inheritdoc />
    public override string ToString() => Hex;

    [GeneratedRegex(@"\A#[0-9A-Fa-f]{6}\z", RegexOptions.CultureInvariant)]
    private static partial Regex RgbPattern();
}
