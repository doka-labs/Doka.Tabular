namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>The business scope of journaled imports and exports, for example <c>users</c> or <c>tenant-42/users/v1</c>.</summary>
[PublicAPI]
public sealed class JournalScope : IEquatable<JournalScope>
{
    private JournalScope(
        string value
    )
    {
        Value = value;
    }

    /// <summary>Gets the scope text.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public bool Equals(
        JournalScope? other
    ) => other is not null && string.Equals(Value, other.Value, StringComparison.Ordinal);

    /// <summary>Creates a scope of 1 to 256 characters without control characters.</summary>
    /// <param name="value">The scope.</param>
    /// <returns>The scope.</returns>
    /// <exception cref="ArgumentException">The scope is empty, too long, or contains control characters.</exception>
    public static JournalScope Create(
        string value
    )
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        if (value.Length > 256
            || value.Any(char.IsControl))
        {
            throw new ArgumentException("A scope has 1 to 256 characters without control characters.", nameof(value));
        }

        return new JournalScope(value);
    }

    /// <inheritdoc />
    public override bool Equals(
        object? obj
    ) => obj is JournalScope other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

    /// <inheritdoc />
    public override string ToString() => Value;

    /// <summary>Compares two scopes ordinally.</summary>
    /// <param name="left">The first scope.</param>
    /// <param name="right">The second scope.</param>
    /// <returns><see langword="true" /> when both are equal.</returns>
    public static bool operator ==(
        JournalScope? left,
        JournalScope? right
    ) => Equals(left, right);

    /// <summary>Compares two scopes ordinally.</summary>
    /// <param name="left">The first scope.</param>
    /// <param name="right">The second scope.</param>
    /// <returns><see langword="true" /> when both differ.</returns>
    public static bool operator !=(
        JournalScope? left,
        JournalScope? right
    ) => !Equals(left, right);
}
