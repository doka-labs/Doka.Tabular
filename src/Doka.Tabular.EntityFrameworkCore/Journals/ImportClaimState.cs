namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>State of an import claim.</summary>
[PublicAPI]
public enum ImportClaimState
{
    /// <summary>An attempt holds the claim and has not ended.</summary>
    Running = 0,

    /// <summary>Data of the file was committed, or the application resolved the claim as imported; the file is a duplicate.</summary>
    Imported = 1,

    /// <summary>The outcome of the holding attempt is unclear; a new attempt waits for recovery or resolution.</summary>
    Unresolved = 2,

    /// <summary>The holding attempt ended safely without changes; a new attempt may take the claim.</summary>
    Released = 3,
}
