using System.Security.Cryptography;
using System.Text;

namespace EventFlow.Api.Security;

internal sealed class PublisherKeys
{
    private readonly Dictionary<string, PublisherKey> keys = new(StringComparer.Ordinal);

    public PublisherKeys(IConfiguration configuration)
    {
        foreach (var section in configuration.GetSection("ApiKeys").GetChildren())
        {
            var settings = section.Get<PublisherKeySettings>();
            if (settings is null || settings.TenantId == Guid.Empty ||
                settings.SecretHash is not { Length: 64 } hash)
            {
                throw new InvalidOperationException("Each ApiKeys entry needs a tenant ID and a SHA-256 hex hash.");
            }

            keys.Add(section.Key, new PublisherKey(
                section.Key, settings.TenantId, settings.CanPublish, settings.CanReadDeliveries,
                settings.CanReplayDeliveries, settings.CanReadEvents, settings.CanManageEndpoints,
                Convert.FromHexString(hash)));
        }
    }

    public PublisherKey? Authenticate(string token)
    {
        var separator = token.IndexOf('.');
        if (separator <= 0 || token.Length - separator - 1 != 43 ||
            !keys.TryGetValue(token[..separator], out var key))
        {
            return null;
        }

        var secret = token.AsSpan(separator + 1);
        var actualHash = SHA256.HashData(Encoding.UTF8.GetBytes(secret.ToString()));
        return CryptographicOperations.FixedTimeEquals(actualHash, key.SecretHash) ? key : null;
    }

    private sealed class PublisherKeySettings
    {
        public Guid TenantId { get; set; }
        public string? SecretHash { get; set; }
        public bool CanPublish { get; set; }
        public bool CanReadDeliveries { get; set; }
        public bool CanReplayDeliveries { get; set; }
        public bool CanReadEvents { get; set; }
        public bool CanManageEndpoints { get; set; }
    }

    internal sealed record PublisherKey(string Id, Guid TenantId, bool CanPublish, bool CanReadDeliveries,
        bool CanReplayDeliveries, bool CanReadEvents, bool CanManageEndpoints, byte[] SecretHash);
}
