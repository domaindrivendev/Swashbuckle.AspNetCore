using Microsoft.OpenApi;

namespace Swashbuckle.AspNetCore.SwaggerGen;

internal class ObjectSchema : OpenApiSchema
{
    public override void SerializeAsV2(IOpenApiWriter writer)
    {
        // OpenAPI.NET serializes properties through a private overload, so a property
        // cannot override its own Swagger 2.0 serialization. Adapt a copy of the parent.
        var schema = CreateSwagger2Copy();
        if (Properties != null)
        {
            foreach (var (name, property) in Properties)
            {
                if (property is NullableObjectReferenceSchema nullable)
                {
                    schema ??= (OpenApiSchema)CreateShallowCopy();
                    schema.Properties[name] = nullable.ForSwagger2();
                }
            }
        }

        if (schema != null)
        {
            schema.SerializeAsV2(writer);
        }
        else
        {
            base.SerializeAsV2(writer);
        }
    }

    protected virtual OpenApiSchema CreateSwagger2Copy() => null;
}
