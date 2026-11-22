
namespace EventFlow.Domain.Entities;

public sealed class Endpoint
{
    private Endpoint() { }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public string Url { get; private set; } = null!;

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    private Endpoint(
        Guid tenantId,
        string url,
        DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
        TenantId = tenantId;
        Url = url;
        IsActive = true;
        CreatedAt = createdAt.ToUniversalTime();
    }

    public static Endpoint Create(
        Guid tenantId,
        string url,
        DateTimeOffset createdAt)
    {
        if (tenantId == Guid.Empty)
            throw new ArgumentException("TenantId cannot be empty.");

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            throw new ArgumentException("Invalid endpoint URL.");

        if (uri.Scheme != Uri.UriSchemeHttp &&
            uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException(
                "Only HTTP and HTTPS endpoints are supported.");
        }

        return new Endpoint(
            tenantId,
            uri.ToString(),
            createdAt);
    }

    public void Activate()
    {
        IsActive = true;
    }

    public void Deactivate()
    {
        IsActive = false;
    }
}
