namespace Doka.Tabular;

/// <summary>Reads a property path of a root object; an absent intermediate object sets <paramref name="missing" />.</summary>
internal delegate TValue PathReader<out TValue>(
    object? root,
    out bool missing
);
