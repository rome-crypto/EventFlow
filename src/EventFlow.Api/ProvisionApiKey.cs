using System.Security.Cryptography;
using System.Text;
using EventFlow.Application.Features.Tenants.Commands.CreateTenant;
using EventFlow.Application.Features.Tenants.Queries.GetTenant;
using Microsoft.AspNetCore.WebUtilities;

namespace EventFlow.Api;

internal static class ProvisionApiKey
{
    public static async Task<int> CreatePublisherAsync(IServiceProvider services, string tenantName)
    {
        await using var scope = services.CreateAsyncScope();
        var createTenant = scope.ServiceProvider.GetRequiredService<CreateTenantHandler>();
        var result = await createTenant.HandleAsync(new CreateTenantCommand(tenantName));
        if (!result.IsSuccess)
        {
            Console.Error.WriteLine(result.Error!.Message);
            return 2;
        }

        WriteKey(result.Value!.Id, "CanPublish");
        return 0;
    }

    public static async Task<int> CreateForTenantAsync(IServiceProvider services, Guid tenantId, string permission)
    {
        await using var scope = services.CreateAsyncScope();
        var tenant = scope.ServiceProvider.GetRequiredService<GetTenantHandler>();
        var result = await tenant.HandleAsync(new GetTenantQuery(tenantId));
        if (!result.IsSuccess)
        {
            Console.Error.WriteLine(result.Error!.Message);
            return 2;
        }

        WriteKey(result.Value!.Id, permission);
        return 0;
    }

    private static void WriteKey(Guid tenantId, string permission)
    {
        var keyId = Guid.NewGuid().ToString("N");
        var secret = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(secret)));

        Console.WriteLine($"ApiKeys__{keyId}__TenantId={tenantId}");
        Console.WriteLine($"ApiKeys__{keyId}__SecretHash={hash}");
        Console.WriteLine($"ApiKeys__{keyId}__{permission}=true");
        Console.WriteLine($"Client key (shown once): {keyId}.{secret}");
    }
}
