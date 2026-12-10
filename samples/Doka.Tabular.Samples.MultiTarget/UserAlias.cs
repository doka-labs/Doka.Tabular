namespace Doka.Tabular.Samples.MultiTarget;

/// <summary>Read-only alias table of the application: tenant and external id to a user.</summary>
public sealed class UserAlias
{
    private UserAlias() { }

    public int TenantId { get; private init; }

    public string ExternalId { get; private init; } = string.Empty;

    public long UserId { get; private init; }

    public static UserAlias Create(
        int tenantId,
        string externalId,
        long userId
    ) => new()
    {
        TenantId = tenantId,
        ExternalId = externalId,
        UserId = userId,
    };
}
