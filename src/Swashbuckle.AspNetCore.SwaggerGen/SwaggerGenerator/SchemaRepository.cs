using Microsoft.OpenApi;

namespace Swashbuckle.AspNetCore.SwaggerGen;

public class SchemaRepository(string documentName = null)
{
    private readonly Dictionary<Type, string> _reservedIds = [];
    private readonly Dictionary<string, Type> _reservedTypes = [];

    public string DocumentName { get; } = documentName;

    public Dictionary<string, IOpenApiSchema> Schemas { get; } = [];

    internal HashSet<Type> UnionTypesInProgress { get; } = [];

    public void RegisterType(Type type, string schemaId)
    {
        if (_reservedTypes.TryGetValue(schemaId, out var conflictingType))
        {
            throw new InvalidOperationException(
                $"Can't use schemaId \"${schemaId}\" for type \"${type}\". " +
                $"The same schemaId is already used for type \"${conflictingType}\"");
        }

        _reservedIds.Add(type, schemaId);
        _reservedTypes.Add(schemaId, type);
    }

    public bool TryLookupByType(Type type, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out OpenApiSchemaReference referenceSchema)
    {
        referenceSchema = null;
        bool result = _reservedIds.TryGetValue(type, out string schemaId);

        if (result)
        {
            referenceSchema = new OpenApiSchemaReference(schemaId);
        }

        return result;
    }

    public OpenApiSchemaReference AddDefinition(string schemaId, OpenApiSchema schema)
    {
        Schemas.Add(schemaId, schema);

        return new(schemaId)
        {
            Default = schema.Default,
            Description = schema.Description,
            Deprecated = schema.Deprecated,
            Examples = schema.Examples,
            ReadOnly = schema.ReadOnly,
            Title = schema.Title,
        };
    }

    public bool ReplaceSchemaId(Type schemaType, string replacementSchemaId)
    {
        ArgumentNullException.ThrowIfNull(schemaType);
        ArgumentException.ThrowIfNullOrEmpty(replacementSchemaId);

        if (_reservedIds.TryGetValue(schemaType, out string oldSchemaId) &&
            oldSchemaId != replacementSchemaId &&
            Schemas.TryGetValue(oldSchemaId, out var targetSchema))
        {
            if (Schemas.TryAdd(replacementSchemaId, targetSchema))
            {
                Schemas.Remove(oldSchemaId);
                _reservedIds.Remove(schemaType);
                _reservedTypes.Remove(oldSchemaId);
                return true;
            }
        }

        return false;
    }
}
