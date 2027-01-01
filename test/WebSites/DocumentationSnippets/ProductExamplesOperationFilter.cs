using System.Text.Json.Nodes;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace DocumentationSnippets;

// begin-snippet: Annotations-NamedResponseExamples
public class ProductExamplesOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (context.MethodInfo is not { } methodInfo ||
            methodInfo.DeclaringType != typeof(ProductsController) ||
            methodInfo.Name != nameof(ProductsController.GetById) ||
            operation.Responses?.TryGetValue("200", out var response) != true ||
            response?.Content?.TryGetValue("application/json", out var content) != true ||
            content is not OpenApiMediaType mediaType)
        {
            return;
        }

        // A media type uses either Example or Examples, not both
        mediaType.Example = null;
        mediaType.Examples ??= new Dictionary<string, IOpenApiExample>();

        mediaType.Examples["Laptop"] = new OpenApiExample
        {
            Value = new JsonObject { ["id"] = 1, ["description"] = "Laptop" }
        };
        mediaType.Examples["Phone"] = new OpenApiExample
        {
            Value = new JsonObject { ["id"] = 2, ["description"] = "Phone" }
        };
    }
}
// end-snippet
