using System.Text.RegularExpressions;

namespace Doka.Tabular.Excel;

/// <summary>
/// Name of an Excel table object: at most 255 characters, starting with a letter, underscore, or backslash, then
/// letters, digits, periods, and underscores, and not a cell reference.
/// </summary>
[PublicAPI]
public sealed partial class ExcelTableName : IEquatable<ExcelTableName>
{
    private ExcelTableName(
        string value
    )
    {
        Value = value;
    }

    /// <summary>Gets the name.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public bool Equals(
        ExcelTableName? other
    ) => other is not null && string.Equals(Value, other.Value, StringComparison.OrdinalIgnoreCase);

    /// <summary>Creates a table name.</summary>
    /// <param name="value">The name.</param>
    /// <returns>The validated name.</returns>
    /// <exception cref="ArgumentException">The name violates the Excel rules.</exception>
    public static ExcelTableName Create(
        string value
    )
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length is 0 or > 255
            || !NamePattern()
                .IsMatch(value)
            || CellReference()
                .IsMatch(value)
            || value.Equals("R", StringComparison.OrdinalIgnoreCase)
            || value.Equals("C", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("The table name violates the Excel naming rules.", nameof(value));
        }

        return new ExcelTableName(value);
    }

    internal static ExcelTableName Automatic(
        string value
    ) => new(value);

    /// <inheritdoc />
    public override bool Equals(
        object? obj
    ) => obj is ExcelTableName other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Value);

    /// <inheritdoc />
    public override string ToString() => Value;

    [GeneratedRegex(@"\A[\p{L}_\\][\p{L}\p{Nd}._]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex NamePattern();

    [GeneratedRegex(@"\A([A-Za-z]{1,3}[0-9]+|[Rr][0-9]*[Cc][0-9]*)\z", RegexOptions.CultureInvariant)]
    private static partial Regex CellReference();
}
