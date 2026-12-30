using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace EventFlow.Api.Security;

internal static class ApiOpenApi
{
    public static void Configure(OpenApiOptions options)
    {
        options.AddDocumentTransformer((document, _, _) =>
        {
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            document.Components.SecuritySchemes[PublisherAuthentication.SchemeName] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                Description = "Operator-issued EventFlow API key."
            };
            return Task.CompletedTask;
        });

        options.AddOperationTransformer((operation, context, _) =>
        {
            var metadata = context.Description.ActionDescriptor.EndpointMetadata;
            var permissions = metadata.OfType<IAuthorizeData>()
                .Select(data => data.Policy).Where(policy => policy is not null).Distinct().ToArray();
            if (permissions.Length == 0 || metadata.OfType<IAllowAnonymous>().Any())
                return Task.CompletedTask;

            var bearer = new OpenApiSecuritySchemeReference(PublisherAuthentication.SchemeName, context.Document);
            operation.Security = [new OpenApiSecurityRequirement { [bearer] = [] }];
            var permissionText = $"Required API key permission: {string.Join(", ", permissions)}.";
            operation.Description = operation.Description is null
                ? permissionText
                : $"{operation.Description}\n\n{permissionText}";
            operation.Responses ??= new OpenApiResponses();
            operation.Responses.TryAdd("401", new OpenApiResponse { Description = "Missing or invalid key." });
            operation.Responses.TryAdd("403", new OpenApiResponse { Description = "Permission denied." });
            return Task.CompletedTask;
        });
    }
}
