using Microsoft.OpenApi;

namespace Swashbuckle.AspNetCore.SwaggerGen;

internal sealed class NullableObjectReferenceSchema : OpenApiSchema
{
    public NullableObjectReferenceSchema(OpenApiSchemaReference reference)
    {
        // OpenAPI 3.0 needs a type alongside nullable. The enum limits the second
        // alternative to null, and "not" excludes it if the reference already accepts null.
        OneOf =
        [
            reference,
            new OpenApiSchema
            {
                Type = JsonSchemaType.Object | JsonSchemaType.Null,
                Enum = [null],
                Not = reference,
            },
        ];
    }

    public override void SerializeAsV2(IOpenApiWriter writer) => ForSwagger2().SerializeAsV2(writer);

    public OpenApiSchema ForSwagger2()
    {
        var schema = (OpenApiSchema)CreateShallowCopy();

        // OpenAPI.NET downgrades the first alternative to allOf. Signal x-nullable
        // unless a filter has replaced the alternatives or removed nullability.
        if (OneOf is [OpenApiSchemaReference reference, { Type: { } type, Not: var excluded, Enum: [null] }] &&
            ReferenceEquals(reference, excluded) &&
            type.HasFlag(JsonSchemaType.Null) &&
            Extensions?.ContainsKey("x-nullable") != true)
        {
            schema.Type ??= JsonSchemaType.Null;
        }

        return schema;
    }
}
