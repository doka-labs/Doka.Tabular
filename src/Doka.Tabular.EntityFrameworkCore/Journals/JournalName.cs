namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Name of a journal; compared with <see cref="StringComparison.OrdinalIgnoreCase" />. <c>default</c> is reserved.</summary>
[PublicAPI]
public sealed class JournalName : IEquatable<JournalName>
{
    private JournalName(
        string value
    )
    {
        Value = value;
    }

    /// <summary>Gets the name of the standard journal.</summary>
    public static JournalName Default { get; } = new("default");

    /// <summary>Gets the name.</summary>
    public string Value { get; }

    internal string Key => Value.ToLowerInvariant();

    /// <inheritdoc />
    public bool Equals(
        JournalName? other
    ) => other is not null && Value.Equals(other.Value, StringComparison.OrdinalIgnoreCase);

    /// <summary>Creates a journal name of 1 to 64 ASCII letters, digits, hyphens, or underscores.</summary>
    /// <param name="value">The name.</param>
    /// <returns>The name.</returns>
    /// <exception cref="ArgumentException">The name is empty, too long, contains other characters, or is <c>default</c>.</exception>
    public static JournalName Create(
        string value
    )
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        if (value.Length > 64
            || !value.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_'))
        {
            throw new ArgumentException(
                "A journal name has 1 to 64 ASCII letters, digits, hyphens, or underscores.",
                nameof(value));
        }

        if (value.Equals(Default.Value, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("The name default is reserved for the standard journal.", nameof(value));
        }

        return new JournalName(value);
    }

    /// <inheritdoc />
    public override bool Equals(
        object? obj
    ) => obj is JournalName other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Value);

    /// <inheritdoc />
    public override string ToString() => Value;
}
