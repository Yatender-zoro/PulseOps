using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace PulseOps.Api.Swagger;

public sealed class ApiKeyHeaderOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var path = context.ApiDescription.RelativePath?.TrimStart('/');
        if (string.IsNullOrEmpty(path) || !path.StartsWith("api/", StringComparison.OrdinalIgnoreCase))
            return;

        var scheme = path.Equals("api/events", StringComparison.OrdinalIgnoreCase) &&
                     string.Equals(context.ApiDescription.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase)
            ? "ProjectApiKey"
            : "AdminApiKey";

        operation.Security ??= new List<OpenApiSecurityRequirement>();
        operation.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference(scheme, context.Document)] = new List<string>()
        });
    }
}
