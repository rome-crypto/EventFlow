namespace EventFlow.Worker;

internal sealed record WebhookReceiver(Uri Url, byte[] Secret)
{
    internal static Dictionary<(Guid TenantId, Guid EndpointId), WebhookReceiver> Load(
        IConfigurationSection configuration)
    {
        var receivers = new Dictionary<(Guid, Guid), WebhookReceiver>();
        foreach (var section in configuration.GetChildren())
        {
            if (!Guid.TryParse(section["TenantId"], out var tenantId) || tenantId == Guid.Empty ||
                !Guid.TryParse(section["EndpointId"], out var endpointId) || endpointId == Guid.Empty ||
                !TryGetHttpsUrl(section["Url"], out var url))
            {
                throw new InvalidOperationException("Each receiver needs a tenant, endpoint, and an HTTPS URL without user info or fragment.");
            }

            var secret = new byte[32];
            if (!Convert.TryFromBase64String(section["SigningKey"] ?? "", secret, out var bytes) ||
                bytes != secret.Length)
            {
                throw new InvalidOperationException("A receiver signing key must be 32 random bytes encoded in Base64.");
            }

            if (!receivers.TryAdd((tenantId, endpointId), new WebhookReceiver(url!, secret)))
                throw new InvalidOperationException("Only one receiver may be configured per tenant and endpoint.");
        }

        return receivers;
    }

    internal static bool TryGetHttpsUrl(string? value, out Uri? uri) =>
        Uri.TryCreate(value, UriKind.Absolute, out uri) &&
        uri.Scheme == Uri.UriSchemeHttps && !string.IsNullOrEmpty(uri.Host) &&
        string.IsNullOrEmpty(uri.UserInfo) && string.IsNullOrEmpty(uri.Fragment);
}
