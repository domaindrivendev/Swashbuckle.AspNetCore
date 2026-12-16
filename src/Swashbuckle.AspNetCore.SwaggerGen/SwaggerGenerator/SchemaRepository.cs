using Microsoft.OpenApi;

namespace Swashbuckle.AspNetCore.SwaggerGen;

public class SchemaRepository(string documentName = null)
{
    private readonly Dictionary<Type, string> _reservedIds = [];
    private Dictionary<string, Action<IOpenApiSchema>> _pendingReferences;

    public string DocumentName { get; } = documentName;

    public Dictionary<string, IOpenApiSchema> Schemas { get; } = [];

    internal HashSet<Type> UnionTypesInProgress { get; } = [];

    public void RegisterType(Type type, string schemaId)
    {
        if (_reservedIds.ContainsValue(schemaId))
        {
            var conflictingType = _reservedIds.First(entry => entry.Value == schemaId).Key;

            throw new InvalidOperationException(
                $"Can't use schemaId \"${schemaId}\" for type \"${type}\". " +
                $"The same schemaId is already used for type \"${conflictingType}\"");
        }

        _reservedIds.Add(type, schemaId);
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

    internal void WhenDefinitionAvailable(string schemaId, Action<IOpenApiSchema> action)
    {
        if (Schemas.TryGetValue(schemaId, out var schema))
        {
            action(schema);
            return;
        }

        // Recursive references can point to a type whose schema filters have not run yet.
        _pendingReferences ??= [];
        _pendingReferences[schemaId] = _pendingReferences.GetValueOrDefault(schemaId) + action;
    }

    public OpenApiSchemaReference AddDefinition(string schemaId, OpenApiSchema schema)
    {
        Schemas.Add(schemaId, schema);

        if (_pendingReferences != null && _pendingReferences.Remove(schemaId, out var action))
        {
            action(schema);
        }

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
                return true;
            }
        }

        return false;
    }
}
