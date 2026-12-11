namespace Doka.Tabular;

/// <summary>
/// Behavior when a needed key is missing from <c>Translations</c>; a call without translations misses every key.
/// </summary>
[PublicAPI]
public enum MissingTranslationBehavior
{
    /// <summary>The call fails with <c>tabular.translation.missing</c>.</summary>
    Error,

    /// <summary>The fixed text is used; without a fixed text it remains an error.</summary>
    UseFixedText,
}
