using EventFlow.Domain.Common;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Domain.Entities;

public sealed class Endpoint : AggregateRoot<EndpointId>
{
    private Endpoint() { }

    public TenantId TenantId { get; private set; }

    public WebhookUrl Url { get; private set; } = null!;

    public bool IsActive { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private Endpoint(
        EndpointId id,
        TenantId tenantId,
        WebhookUrl url,
        DateTimeOffset createdAt)
        : base(id)
    {
        TenantId = tenantId;
        Url = url;
        IsActive = true;
        CreatedAt = createdAt.ToUniversalTime();
    }

    public static Endpoint Create(
        TenantId tenantId,
        WebhookUrl url,
        DateTimeOffset createdAt)
    {
        if (tenantId.Value == Guid.Empty)
            throw new ArgumentException("TenantId cannot be empty.");

        ArgumentNullException.ThrowIfNull(url);

        return new Endpoint(
            EndpointId.New(),
            tenantId,
            url,
            createdAt);
    }

    public void UpdateUrl(WebhookUrl url)
    {
        ArgumentNullException.ThrowIfNull(url);
        Url = url;
    }
    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
    public void Delete()
    {
        IsActive = false;
        IsDeleted = true;
    }
}
