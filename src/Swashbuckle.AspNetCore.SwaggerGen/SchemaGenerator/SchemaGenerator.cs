using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.OpenApi;

namespace Swashbuckle.AspNetCore.SwaggerGen;

public class SchemaGenerator(
    SchemaGeneratorOptions generatorOptions,
    ISerializerDataContractResolver serializerDataContractResolver) : ISchemaGenerator
{
    private readonly SchemaGeneratorOptions _generatorOptions = generatorOptions;
    private readonly ISerializerDataContractResolver _serializerDataContractResolver = serializerDataContractResolver;

    public IOpenApiSchema GenerateSchema(
        Type modelType,
        SchemaRepository schemaRepository,
        MemberInfo memberInfo = null,
        ParameterInfo parameterInfo = null,
        ApiParameterRouteInfo routeInfo = null)
    {
        if (memberInfo != null)
        {
            return GenerateSchemaForMember(modelType, schemaRepository, memberInfo);
        }
        else if (parameterInfo != null)
        {
            return GenerateSchemaForParameter(modelType, schemaRepository, parameterInfo, routeInfo);
        }
        else
        {
            return GenerateSchemaForType(modelType, schemaRepository, routeInfo);
        }
    }

    private IOpenApiSchema GenerateSchemaForMember(
        Type modelType,
        SchemaRepository schemaRepository,
        MemberInfo memberInfo,
        DataProperty dataProperty = null)
    {
        var dataContract = GetDataContractFor(modelType);

        var schema = _generatorOptions.UseOneOfForPolymorphism && IsBaseTypeWithKnownTypesDefined(dataContract, out var knownTypesDataContracts)
            ? GeneratePolymorphicSchema(dataContract, schemaRepository, knownTypesDataContracts)
            : GenerateConcreteSchema(dataContract, schemaRepository);

        if (schema is OpenApiSchemaReference reference)
        {
            if (_generatorOptions.UseAllOfToExtendReferenceSchemas)
            {
                schema = new OpenApiSchema() { AllOf = [reference] };
            }
            else
            {
                var customAttributes = memberInfo.GetInlineAndMetadataAttributes();

                var defaultValueAttribute = customAttributes.OfType<DefaultValueAttribute>().FirstOrDefault();
                if (defaultValueAttribute != null)
                {
                    reference.Default = GenerateDefaultValue(dataContract, modelType, defaultValueAttribute.Value);
                }

                var obsoleteAttribute = customAttributes.OfType<ObsoleteAttribute>().FirstOrDefault();
                if (obsoleteAttribute != null)
                {
                    reference.Deprecated = true;
                }
            }
        }

        if (schema is OpenApiSchema concrete)
        {
            var customAttributes = memberInfo.GetInlineAndMetadataAttributes();

            // Nullable, ReadOnly & WriteOnly are only relevant for Schema "properties" (i.e. where dataProperty is non-null)
            if (dataProperty != null)
            {
                var requiredAttribute = customAttributes.OfType<RequiredAttribute>().FirstOrDefault();

                // "nullable" cannot be used without "type", however this was added in a patch
                // change to OpenAPI 3.0 which would cause compatibility issues for existing users
                // if it were changed, so this is intentionally not compliant with the OpenAPI specification.
                // See https://github.com/domaindrivendev/Swashbuckle.AspNetCore/issues/3683#issuecomment-3593065197.
                var nullable = IsNullable(requiredAttribute, dataProperty, memberInfo);
                SetNullable(concrete, nullable);

                concrete.ReadOnly = dataProperty.IsReadOnly;
                concrete.WriteOnly = dataProperty.IsWriteOnly;
                concrete.MinLength = modelType == typeof(string) && requiredAttribute is { AllowEmptyStrings: false } ? 1 : null;
            }

            var defaultValueAttribute = customAttributes.OfType<DefaultValueAttribute>().FirstOrDefault();
            if (defaultValueAttribute != null)
            {
                concrete.Default = GenerateDefaultValue(dataContract, modelType, defaultValueAttribute.Value);
            }

            var obsoleteAttribute = customAttributes.OfType<ObsoleteAttribute>().FirstOrDefault();
            if (obsoleteAttribute != null)
            {
                concrete.Deprecated = true;
            }

            // NullableAttribute behaves differently for Dictionaries
            if (schema.AdditionalPropertiesAllowed && modelType.IsGenericType)
            {
                var genericTypes = modelType
                    .GetInterfaces()
                    .Concat([modelType])
                    .Where(t => t.IsGenericType)
                    .ToArray();

                var isDictionaryType = genericTypes.Any(static (type) =>
                {
                    var definition = type.GetGenericTypeDefinition();
                    return definition == typeof(IDictionary<,>) || definition == typeof(IReadOnlyDictionary<,>);
                });

                if (isDictionaryType && schema.AdditionalProperties is OpenApiSchema additionalProperties)
                {
                    SetNullable(additionalProperties, !memberInfo.IsDictionaryValueNonNullable());
                }
            }

            schema.ApplyValidationAttributes(customAttributes);
        }

        ApplyFilters(schema, modelType, schemaRepository, memberInfo: memberInfo);

        return schema;
    }

    private bool IsNullable(RequiredAttribute requiredAttribute, DataProperty dataProperty, MemberInfo memberInfo)
    {
        return dataProperty.IsNullable && requiredAttribute == null;
    }

    private IOpenApiSchema GenerateSchemaForParameter(
        Type modelType,
        SchemaRepository schemaRepository,
        ParameterInfo parameterInfo,
        ApiParameterRouteInfo routeInfo)
    {
        var dataContract = GetDataContractFor(modelType);

        var schema = _generatorOptions.UseOneOfForPolymorphism && IsBaseTypeWithKnownTypesDefined(dataContract, out var knownTypesDataContracts)
            ? GeneratePolymorphicSchema(dataContract, schemaRepository, knownTypesDataContracts)
            : GenerateConcreteSchema(dataContract, schemaRepository);

        if (schema is OpenApiSchemaReference reference)
        {
            if (_generatorOptions.UseAllOfToExtendReferenceSchemas)
            {
                schema = new OpenApiSchema() { AllOf = [reference] };
            }
            else
            {
                var customAttributes = parameterInfo.GetCustomAttributes();

                var defaultValue = parameterInfo.HasDefaultValue
                    ? parameterInfo.DefaultValue
                    : customAttributes.OfType<DefaultValueAttribute>().FirstOrDefault()?.Value;

                if (defaultValue != null)
                {
                    reference.Default = GenerateDefaultValue(dataContract, modelType, defaultValue);
                }
            }
        }

        if (schema is OpenApiSchema concrete)
        {
            var customAttributes = parameterInfo.GetCustomAttributes();

            var defaultValue = parameterInfo.HasDefaultValue
                ? parameterInfo.DefaultValue
                : customAttributes.OfType<DefaultValueAttribute>().FirstOrDefault()?.Value;

            if (defaultValue != null)
            {
                concrete.Default = GenerateDefaultValue(dataContract, modelType, defaultValue);
            }

            schema.ApplyValidationAttributes(customAttributes);
            if (routeInfo != null)
            {
                schema.ApplyRouteConstraints(routeInfo);
            }
        }

        ApplyFilters(schema, modelType, schemaRepository, parameterInfo: parameterInfo);

        return schema;
    }

#if NET11_0_OR_GREATER
    private bool TryGenerateUnionSchema(Type modelType, SchemaRepository schemaRepository, out OpenApiSchema schema)
    {
        schema = null;

        if (_serializerDataContractResolver is not JsonSerializerDataContractResolver stjResolver ||
            !stjResolver.TryGetUnionCaseTypes(modelType, out var cases))
        {
            return false;
        }

        // A union that has been registered as a component is referenced instead of being inlined
        if (schemaRepository.TryLookupByType(modelType, out var reference))
        {
            schema = CreateUnionReferenceSchema(reference);
            return true;
        }

        // If the union is (directly or indirectly) one of its own cases, then register it as a
        // component so that the recursive occurrence can reference it instead of being expanded.
        if (!schemaRepository.UnionTypesInProgress.Add(modelType))
        {
            schemaRepository.RegisterType(modelType, _generatorOptions.SchemaIdSelector(modelType));
            schemaRepository.TryLookupByType(modelType, out reference);
            schema = CreateUnionReferenceSchema(reference);
            return true;
        }

        try
        {
            var unionSchema = new OpenApiSchema
            {
                AnyOf = [.. cases.Select(c => GenerateSchema(c, schemaRepository))],
            };

            if (schemaRepository.TryLookupByType(modelType, out reference))
            {
                ApplyFilters(unionSchema, modelType, schemaRepository);
                schema = CreateUnionReferenceSchema(schemaRepository.AddDefinition(reference.Reference.Id, unionSchema));
            }
            else
            {
                schema = unionSchema;
            }

            return true;
        }
        finally
        {
            schemaRepository.UnionTypesInProgress.Remove(modelType);
        }
    }

    // A reference cannot be made nullable, so a referenced union is wrapped in an anyOf, the same as
    // an inlined union, so that null can be added as one of its members if the union is nullable.
    private static OpenApiSchema CreateUnionReferenceSchema(OpenApiSchemaReference reference)
        => new() { AnyOf = [reference] };
#endif

    private IOpenApiSchema GenerateSchemaForType(Type modelType, SchemaRepository schemaRepository, ApiParameterRouteInfo routeInfo = null)
    {
        var dataContract = GetDataContractFor(modelType);

        var schema = _generatorOptions.UseOneOfForPolymorphism && IsBaseTypeWithKnownTypesDefined(dataContract, out var knownTypesDataContracts)
            ? GeneratePolymorphicSchema(dataContract, schemaRepository, knownTypesDataContracts)
            : GenerateConcreteSchema(dataContract, schemaRepository);

        if (routeInfo?.Constraints is not null)
        {
            schema.ApplyRouteConstraints(routeInfo);
        }

        ApplyFilters(schema, modelType, schemaRepository);

        if (Nullable.GetUnderlyingType(modelType) != null && schema is OpenApiSchema concrete)
        {
            SetNullable(concrete, true);
        }

        return schema;
    }

    internal IOpenApiSchema GenerateSchemaForResponse(Type modelType, SchemaRepository schemaRepository)
    {
        // MVC writes an IAsyncEnumerable<T> response value as a JSON array: System.Text.Json streams it,
        // and the Newtonsoft.Json formatter buffers it into a list first. So if the serializer describes the
        // type as an object, it's described as an array here instead, still as the same type for custom
        // mappings and schema filters. Only the response value is buffered, so a property keeps its schema.
        if (modelType.IsConstructedFrom(typeof(IAsyncEnumerable<>), out var asyncEnumerableType) &&
            GetDataContractFor(modelType) is { DataType: DataType.Object } dataContract)
        {
            var arrayDataContract = DataContract.ForArray(
                underlyingType: modelType,
                itemType: asyncEnumerableType.GenericTypeArguments[0],
                jsonConverter: dataContract.JsonConverter);

            // Kept inline, as the items can be the response type itself, whose component is its object schema
            var schema = TryGetCustomTypeMapping(modelType, out var customSchemaFactory)
                ? customSchemaFactory()
                : CreateArraySchema(arrayDataContract, schemaRepository);

            ApplyFilters(schema, modelType, schemaRepository);

            return schema;
        }

        return GenerateSchemaForType(modelType, schemaRepository);
    }

    private DataContract GetDataContractFor(Type modelType)
    {
        return _serializerDataContractResolver.GetDataContractForType(modelType);
    }

    private bool IsBaseTypeWithKnownTypesDefined(DataContract dataContract, out IEnumerable<DataContract> knownTypesDataContracts)
    {
        knownTypesDataContracts = null;

        if (dataContract.DataType != DataType.Object)
        {
            return false;
        }

        var subTypes = _generatorOptions.SubTypesSelector(dataContract.UnderlyingType);

        if (!subTypes.Any())
        {
            return false;
        }

        var knownTypes = !dataContract.UnderlyingType.IsAbstract
            ? new[] { dataContract.UnderlyingType }.Union(subTypes)
            : subTypes;

        knownTypesDataContracts = knownTypes.Select(GetDataContractFor);
        return true;
    }

    private OpenApiSchema GeneratePolymorphicSchema(
        DataContract dataContract,
        SchemaRepository schemaRepository,
        IEnumerable<DataContract> knownTypesDataContracts)
    {
        return new OpenApiSchema
        {
            OneOf = [.. knownTypesDataContracts.Select(allowedTypeDataContract => GenerateKnownTypeSchema(dataContract, allowedTypeDataContract, schemaRepository))]
        };
    }

    private IOpenApiSchema GenerateKnownTypeSchema(
        DataContract baseTypeDataContract,
        DataContract knownTypeDataContract,
        SchemaRepository schemaRepository)
    {
        var schema = GenerateConcreteSchema(knownTypeDataContract, schemaRepository);

        // If the default mapping of a concrete base type is one of its subtypes, then payloads without the discriminator
        // property are only valid for that subtype. The discriminator property cannot be required by the schema of the
        // base type as it is extended by the schema of the subtype, so it is instead required by the alternative for it.
        if (knownTypeDataContract.UnderlyingType == baseTypeDataContract.UnderlyingType &&
            GetDiscriminatorDefaultMappingType(baseTypeDataContract) is { } defaultMappingType &&
            defaultMappingType != baseTypeDataContract.UnderlyingType &&
            GetDiscriminatorName(baseTypeDataContract) is { } discriminatorName)
        {
            // The requirement is a separate member of the allOf, as some tools treat an allOf with a single
            // member as a reference to that member and ignore any other keywords alongside the allOf.
            return new OpenApiSchema
            {
                AllOf =
                [
                    schema,
                    new OpenApiSchema { Required = new SortedSet<string>() { discriminatorName } },
                ],
            };
        }

        return schema;
    }

    private static readonly Type[] BinaryStringTypes =
    [
        typeof(IFormFile),
        typeof(FileResult),
        typeof(Stream),
        typeof(System.IO.Pipelines.PipeReader),
    ];

    private IOpenApiSchema GenerateConcreteSchema(DataContract dataContract, SchemaRepository schemaRepository)
    {
        if (TryGetCustomTypeMapping(dataContract.UnderlyingType, out Func<IOpenApiSchema> customSchemaFactory))
        {
            return customSchemaFactory();
        }

#if NET11_0_OR_GREATER
        if (TryGenerateUnionSchema(dataContract.UnderlyingType, schemaRepository, out var unionSchema))
        {
            return unionSchema;
        }
#endif

        if (dataContract.UnderlyingType.IsAssignableToOneOf(BinaryStringTypes))
        {
            return new OpenApiSchema { Type = JsonSchemaTypes.String, Format = "binary" };
        }

        Func<OpenApiSchema> schemaFactory;
        bool returnAsReference;

        switch (dataContract.DataType)
        {
            case DataType.Boolean:
            case DataType.Integer:
            case DataType.Number:
            case DataType.String:
                {
                    schemaFactory = () => CreatePrimitiveSchema(dataContract);
                    returnAsReference = dataContract.UnderlyingType.IsEnum && !_generatorOptions.UseInlineDefinitionsForEnums;
                    break;
                }

            case DataType.Array:
                {
                    schemaFactory = () => CreateArraySchema(dataContract, schemaRepository);
                    returnAsReference = dataContract.UnderlyingType == dataContract.ArrayItemType;
                    break;
                }

            case DataType.Dictionary:
                {
                    schemaFactory = () => CreateDictionarySchema(dataContract, schemaRepository);
                    returnAsReference = dataContract.UnderlyingType == dataContract.DictionaryValueType;
                    break;
                }

            case DataType.Object:
                {
                    schemaFactory = () => CreateObjectSchema(dataContract, schemaRepository);
                    returnAsReference = true;
                    break;
                }

            default:
                {
                    schemaFactory = () => new OpenApiSchema();
                    returnAsReference = false;
                    break;
                }
        }

        return returnAsReference
            ? GenerateReferencedSchema(dataContract, schemaRepository, schemaFactory)
            : schemaFactory();
    }

    private bool TryGetCustomTypeMapping(Type modelType, out Func<IOpenApiSchema> schemaFactory)
    {
        return
            _generatorOptions.CustomTypeMappings.TryGetValue(modelType, out schemaFactory) ||
            (modelType.IsConstructedGenericType && _generatorOptions.CustomTypeMappings.TryGetValue(modelType.GetGenericTypeDefinition(), out schemaFactory));
    }

    private OpenApiSchema CreatePrimitiveSchema(DataContract dataContract)
    {
        var schema = new OpenApiSchema
        {
            Type = FromDataType(dataContract.DataType),
            Format = dataContract.DataFormat
        };

        var underlyingType = dataContract.UnderlyingType;

        if (underlyingType.IsEnum)
        {
            var enumValues = underlyingType.GetEnumValues().Cast<object>();

            /*
            See https://github.com/domaindrivendev/Swashbuckle.AspNetCore/pull/3428
            if (dataContract.UnderlyingType != underlyingType)
            {
                SetNullable(schema, true);
                enumValues = enumValues.Append(null);
            }*/

            schema.Enum = [.. enumValues
                .Select(value => dataContract.JsonConverter(value))
                .DistinctBy(CanonicalJsonValue)
                .Select(JsonModelFactory.CreateFromJson)];

            if (_generatorOptions.UseOneOfForEnums)
            {
                // Use the annotated enumerations pattern from OpenAPI 3.1 so that each
                // member can carry its own title and description.
                // See https://spec.openapis.org/oas/v3.1.1.html#annotated-enumerations
                // The complete parent "enum" above is kept alongside the annotations:
                // Swagger UI builds the dropdown for an enum parameter by merging only
                // oneOf[0], so without it every choice but the first would be missing.
                schema.OneOf =
                [
                    .. underlyingType
                        .GetFields(BindingFlags.Public | BindingFlags.Static)
                        .GroupBy(field => CanonicalJsonValue(dataContract.JsonConverter(field.GetValue(null))))
                        .Select(group =>
                        {
                            var fields = group.ToArray();
                            var memberSchema = new OpenApiSchema
                            {
                                Enum = [JsonModelFactory.CreateFromJson(group.Key)],
                                Title = fields[0].Name,
                                Description = fields
                                    .Select(field => field.GetCustomAttribute<DescriptionAttribute>()?.Description)
                                    .FirstOrDefault(description => !string.IsNullOrEmpty(description)),
                            };

                            // Grouping is by serialized value, so distinct CLR values
                            // can share a member schema. Record the group for the XML
                            // comments filter, which cannot reconstruct it on its own.
                            EnumMemberSchemaGroups.Register(memberSchema, fields);

                            return (IOpenApiSchema)memberSchema;
                        }),
                ];
            }
        }

        return schema;
    }

    private OpenApiSchema CreateArraySchema(DataContract dataContract, SchemaRepository schemaRepository)
    {
        var hasUniqueItems =
            dataContract.UnderlyingType.IsConstructedFrom(typeof(ISet<>), out _) ||
            dataContract.UnderlyingType.IsConstructedFrom(typeof(IReadOnlySet<>), out _) ||
            dataContract.UnderlyingType.IsConstructedFrom(typeof(IImmutableSet<>), out _) ||
            dataContract.UnderlyingType.IsConstructedFrom(typeof(KeyedCollection<,>), out _);

        return new OpenApiSchema
        {
            Type = JsonSchemaTypes.Array,
            Items = GenerateSchema(dataContract.ArrayItemType, schemaRepository),
            UniqueItems = hasUniqueItems ? true : null
        };
    }

    private OpenApiSchema CreateDictionarySchema(DataContract dataContract, SchemaRepository schemaRepository)
    {
        var knownKeysProperties = dataContract.DictionaryKeys?.ToDictionary(
            name => name,
            _ => GenerateSchema(dataContract.DictionaryValueType, schemaRepository));

        if (knownKeysProperties?.Count > 0)
        {
            // This is a special case where the set of key values is known (e.g. if the key type is an enum)
            return new OpenApiSchema
            {
                Type = JsonSchemaTypes.Object,
                Properties = knownKeysProperties,
                AdditionalPropertiesAllowed = false
            };
        }

        return new OpenApiSchema
        {
            Type = JsonSchemaTypes.Object,
            AdditionalPropertiesAllowed = true,
            AdditionalProperties = GenerateSchema(dataContract.DictionaryValueType, schemaRepository)
        };
    }

    private OpenApiSchema CreateObjectSchema(DataContract dataContract, SchemaRepository schemaRepository)
    {
        var useDiscriminators = _generatorOptions.UseAllOfForInheritance || _generatorOptions.UseOneOfForPolymorphism;

        // The discriminator property is optional if there is a default mapping, but that is only
        // supported by OpenAPI 3.2, so the schema needs to require it for earlier versions.
        OpenApiSchema schema =
            useDiscriminators &&
            GetDiscriminatorDefaultMappingType(dataContract) != null &&
            GetDiscriminatorName(dataContract) != null &&
            IsBaseTypeWithKnownTypesDefined(dataContract, out _)
            ? new DefaultMappingDiscriminatorSchema()
            : new OpenApiSchema();

        schema.Type = JsonSchemaTypes.Object;
        schema.Properties = new Dictionary<string, IOpenApiSchema>();
        schema.Required = new SortedSet<string>();
        schema.AdditionalPropertiesAllowed = false;

        OpenApiSchema root = schema;
        var applicableDataProperties = dataContract.ObjectProperties;

        if (useDiscriminators)
        {
            if (IsKnownSubType(dataContract, out var baseTypeDataContract))
            {
                var baseTypeSchema = GenerateConcreteSchema(baseTypeDataContract, schemaRepository);

                // If the base type has a default mapping then its discriminator property is optional, so it
                // needs to be required by any other subtype so that only the default mapping is valid for
                // payloads without the discriminator property.
                if (GetDiscriminatorDefaultMappingType(baseTypeDataContract) is { } defaultMappingType &&
                    defaultMappingType != dataContract.UnderlyingType &&
                    GetDiscriminatorName(baseTypeDataContract) is { } baseDiscriminatorName)
                {
                    schema.Required.Add(baseDiscriminatorName);
                }

                if (_generatorOptions.UseAllOfForInheritance)
                {
                    root = new OpenApiSchema();
                    root.AllOf ??= [];
                    root.AllOf.Add(baseTypeSchema);
                }
                else
                {
                    schema.AllOf ??= [];
                    schema.AllOf.Add(baseTypeSchema);
                }

                // If the property is declared on a type other than the one we just added as a base (or one of its parents)
                // See https://github.com/domaindrivendev/Swashbuckle.AspNetCore/issues/3201.
                // A property without a member can't say where it was declared, so it's compared with the base type's properties by name.
                applicableDataProperties = applicableDataProperties.Where(
                    (dataProperty) => dataProperty.MemberInfo is null
                        ? !baseTypeDataContract.ObjectProperties.Any((baseProperty) => baseProperty.Name == dataProperty.Name)
                        : !baseTypeDataContract.UnderlyingType.IsAssignableTo(dataProperty.MemberInfo.DeclaringType));
            }

            if (IsBaseTypeWithKnownTypesDefined(dataContract, out var knownTypesDataContracts))
            {
                foreach (var knownTypeDataContract in knownTypesDataContracts)
                {
                    // Ensure schema is generated for all known types
                    GenerateConcreteSchema(knownTypeDataContract, schemaRepository);
                }

                if (TryGetDiscriminatorFor(dataContract, schemaRepository, knownTypesDataContracts, out var discriminator))
                {
                    schema.Properties.Add(discriminator.PropertyName, new OpenApiSchema { Type = JsonSchemaTypes.String });

                    // If there is a default mapping then payloads without the discriminator property are valid
                    if (discriminator.DefaultMapping == null)
                    {
                        schema.Required.Add(discriminator.PropertyName);
                    }

                    schema.Discriminator = discriminator;
                }
            }
        }

        foreach (var dataProperty in applicableDataProperties)
        {
            var customAttributes = dataProperty.MemberInfo?.GetInlineAndMetadataAttributes() ?? [];

            if (_generatorOptions.IgnoreObsoleteProperties && customAttributes.OfType<ObsoleteAttribute>().Any())
            {
                continue;
            }

            var memberType = dataProperty.MemberType;

            schema.Properties[dataProperty.Name] = dataProperty.MemberInfo != null
                ? GenerateSchemaForMember(memberType, schemaRepository, dataProperty.MemberInfo, dataProperty)
                : GenerateSchemaForType(memberType, schemaRepository);

            var markNonNullableTypeAsRequired =
                _generatorOptions.NonNullableReferenceTypesAsRequired && !dataProperty.IsNullable;

            if ((
                dataProperty.IsRequired
                || markNonNullableTypeAsRequired
                || customAttributes.OfType<RequiredAttribute>().Any()
                || customAttributes.OfType<System.Runtime.CompilerServices.RequiredMemberAttribute>().Any()
                )
                && !schema.Required.Contains(dataProperty.Name))
            {
                schema.Required.Add(dataProperty.Name);
            }
        }

        if (dataContract.ObjectExtensionDataType != null)
        {
            schema.AdditionalPropertiesAllowed = true;
            schema.AdditionalProperties = GenerateSchema(dataContract.ObjectExtensionDataType, schemaRepository);
        }

        if (root != schema)
        {
            root.AllOf.Add(schema);
        }

        if (schema.Required?.Count > 1)
        {
            schema.Required = new SortedSet<string>(schema.Required);
        }

        return root;
    }

    private bool IsKnownSubType(DataContract dataContract, out DataContract baseTypeDataContract)
    {
        baseTypeDataContract = null;

        var baseType = dataContract.UnderlyingType.BaseType;
        while (baseType != null && baseType != typeof(object))
        {
            if (_generatorOptions.SubTypesSelector(baseType).Contains(dataContract.UnderlyingType))
            {
                baseTypeDataContract = GetDataContractFor(baseType);
                return true;
            }

            baseType = baseType.BaseType;
        }

        return false;
    }

    private bool TryGetDiscriminatorFor(
        DataContract dataContract,
        SchemaRepository schemaRepository,
        IEnumerable<DataContract> knownTypesDataContracts,
        out OpenApiDiscriminator discriminator)
    {
        discriminator = null;

        var discriminatorName = GetDiscriminatorName(dataContract);

        if (discriminatorName == null) return false;

        discriminator = new OpenApiDiscriminator
        {
            PropertyName = discriminatorName
        };

        foreach (var knownTypeDataContract in knownTypesDataContracts)
        {
            var discriminatorValue =
                _generatorOptions.DiscriminatorValueSelector(knownTypeDataContract.UnderlyingType)
                ?? knownTypeDataContract.ObjectTypeNameValue;

            if (discriminatorValue != null)
            {
                if (GenerateConcreteSchema(knownTypeDataContract, schemaRepository) is OpenApiSchemaReference reference)
                {
                    discriminator.Mapping ??= new Dictionary<string, OpenApiSchemaReference>();
                    discriminator.Mapping.Add(discriminatorValue, reference);
                }
            }
        }

        // The default mapping is only supported by OpenAPI 3.2, so it is only emitted when serializing
        // as that version. Microsoft.OpenApi ignores it for earlier versions of the specification.
        if (GetDiscriminatorDefaultMappingType(dataContract) is { } defaultMappingType &&
            GenerateConcreteSchema(GetDataContractFor(defaultMappingType), schemaRepository) is OpenApiSchemaReference defaultMapping)
        {
            discriminator.DefaultMapping = defaultMapping;
        }

        return true;
    }

    private string GetDiscriminatorName(DataContract dataContract)
    {
        return _generatorOptions.DiscriminatorNameSelector(dataContract.UnderlyingType)
            ?? dataContract.ObjectTypeNameProperty;
    }

    private Type GetDiscriminatorDefaultMappingType(DataContract dataContract)
    {
        return _generatorOptions.DiscriminatorDefaultMappingSelector?.Invoke(dataContract.UnderlyingType);
    }

    private OpenApiSchemaReference GenerateReferencedSchema(
        DataContract dataContract,
        SchemaRepository schemaRepository,
        Func<OpenApiSchema> definitionFactory)
    {
        if (schemaRepository.TryLookupByType(dataContract.UnderlyingType, out var referenceSchema))
        {
            return referenceSchema;
        }

        var schemaId = _generatorOptions.SchemaIdSelector(dataContract.UnderlyingType);

        schemaRepository.RegisterType(dataContract.UnderlyingType, schemaId);

        var schema = definitionFactory();

        ApplyFilters(schema, dataContract.UnderlyingType, schemaRepository);

        return schemaRepository.AddDefinition(schemaId, schema);
    }

    private void ApplyFilters(
        IOpenApiSchema schema,
        Type type,
        SchemaRepository schemaRepository,
        MemberInfo memberInfo = null,
        ParameterInfo parameterInfo = null)
    {
        var filterContext = new SchemaFilterContext(
            type: type,
            schemaGenerator: this,
            schemaRepository: schemaRepository,
            memberInfo: memberInfo,
            parameterInfo: parameterInfo);

        foreach (var filter in _generatorOptions.SchemaFilters)
        {
            filter.Apply(schema, filterContext);
        }
    }

    private System.Text.Json.Nodes.JsonNode GenerateDefaultValue(
        DataContract dataContract,
        Type modelType,
        object defaultValue)
    {
        // If the types do not match (e.g. a default which is an integer is specified for a double),
        // attempt to coerce the default value to the correct type so that it can be serialized correctly.
        // See https://github.com/domaindrivendev/Swashbuckle.AspNetCore/issues/2885 and
        // https://github.com/domaindrivendev/Swashbuckle.AspNetCore/issues/2904.
        var defaultValueType = defaultValue?.GetType();

        if (defaultValueType != null && defaultValueType != modelType)
        {
            dataContract = GetDataContractFor(defaultValueType);
        }

        var defaultAsJson = dataContract.JsonConverter(defaultValue);
        return JsonModelFactory.CreateFromJson(defaultAsJson);
    }

    private static void SetNullable(OpenApiSchema schema, bool nullable)
    {
        // See https://github.com/domaindrivendev/Swashbuckle.AspNetCore/issues/3387
        // See https://github.com/domaindrivendev/Swashbuckle.AspNetCore/issues/3936
        //
        // Where nullability is recorded depends on the shape of the schema, and each branch
        // below has a mirror image in the non-nullable case:
        //   * allOf: on "type", as adding a null member breaks the OpenAPI 3.0 output
        //   * anyOf/oneOf: as an extra "null" member, as the composition constrains the value,
        //     plus on "type" when one is present (see below)
        //   * otherwise: on "type", but only when a concrete type is already present
        if (nullable)
        {
            if (schema.AllOf is { Count: > 0 })
            {
                // Do not restructure the composition here: wrapping the allOf in an anyOf
                // prevents client generators from resolving the referenced schema when the
                // document is serialized as OpenAPI 3.0, where the null member is dropped.
                // This makes the OpenAPI 3.1 schema contradictory (the value must be null
                // and satisfy the allOf), which is accepted so that the 3.0 output stays
                // idiomatic and usable by client generators.
                schema.Type ??= JsonSchemaType.Null;
                schema.Type |= JsonSchemaType.Null;
            }
            else if (schema.AnyOf is { Count: > 0 } anyOf)
            {
                TryAddNullSchema(anyOf);
                WidenTypeToAllowNull(schema);
                AddNullToEnum(schema);
            }
            else if (schema.OneOf is { Count: > 0 } oneOf)
            {
                TryAddNullSchema(oneOf);
                WidenTypeToAllowNull(schema);
                AddNullToEnum(schema);
            }
            else if (schema.Type.HasValue)
            {
                // A schema without a "type" already validates every JSON type, including null,
                // so the null flag is only added when a concrete type is present. That reasoning
                // does not extend to the compositions above: their members restrict which types
                // are valid, so an absent "type" does not admit null and it must be added.
                schema.Type |= JsonSchemaType.Null;
            }
        }
        else if (schema.AnyOf is { Count: > 0 } anyOf)
        {
            TryRemoveNullSchema(anyOf);
            ClearNullFromType(schema);
            RemoveNullFromEnum(schema);
        }
        else if (schema.OneOf is { Count: > 0 } oneOf)
        {
            TryRemoveNullSchema(oneOf);
            ClearNullFromType(schema);
            RemoveNullFromEnum(schema);
        }
        else if (schema.Type.HasValue)
        {
            // An allOf composition falls through to here, as "type" is where the
            // nullable case above records its nullability.
            ClearNullFromType(schema);
        }
    }

    private static void WidenTypeToAllowNull(OpenApiSchema schema)
    {
        // A "type" alongside anyOf/oneOf still has to be satisfied in OpenAPI 3.1, so
        // e.g. an inline nullable enum ("type": "integer" with a oneOf of its members
        // plus a null member) would reject null unless the type is widened too. With
        // no "type" there is nothing to widen: setting it to "null" alone would
        // restrict the value to null only.
        if (schema.Type.HasValue)
        {
            schema.Type |= JsonSchemaType.Null;
        }
    }

    private static void ClearNullFromType(OpenApiSchema schema)
    {
        // Mirror image of WidenTypeToAllowNull.
        if (schema.Type.HasValue)
        {
            schema.Type &= ~JsonSchemaType.Null;
        }
    }

    private static void AddNullToEnum(OpenApiSchema schema)
    {
        // An annotated enum keeps the complete parent "enum" alongside its oneOf (see
        // CreatePrimitiveSchema), and that array still has to be satisfied, so null has
        // to be added to it as well as to the composition and the type.
        if (schema.Enum is { Count: > 0 } enumValues && !enumValues.Contains(null))
        {
            enumValues.Add(null);
        }
    }

    private static void RemoveNullFromEnum(OpenApiSchema schema)
    {
        // Mirror image of AddNullToEnum.
        schema.Enum?.Remove(null);
    }

    private static void TryAddNullSchema(IList<IOpenApiSchema> schemas)
    {
        // A converter can serialize an enum member as null, giving a branch whose
        // enum is [null] with no type. Adding a second null branch would make
        // oneOf reject null (it would match both), so treat that as present.
        // A branch only admits null when both its type (if any) and its enum
        // (if any) allow it: {"type":"integer","enum":[1,null]} rejects null.
        if (!schemas.Any(static s =>
                (s.Type is not { } type || type.HasFlag(JsonSchemaType.Null)) &&
                (s.Enum is { Count: > 0 } values
                    ? values.Contains(null)
                    : s.Type is { } branchType && branchType.HasFlag(JsonSchemaType.Null))))
        {
            schemas.Add(new OpenApiSchema { Type = JsonSchemaType.Null });
        }
    }

    // JSON Schema equality is by value, so 1, 1.0 and 1e0 are the same enum
    // value even though a converter may spell them differently. Grouping by
    // the raw spelling would create overlapping oneOf branches.
    private static string CanonicalJsonValue(string json)
    {
        if (json is null)
        {
            return "null";
        }

        var node = System.Text.Json.Nodes.JsonNode.Parse(json);
        if (node is System.Text.Json.Nodes.JsonValue value &&
            value.TryGetValue<decimal>(out var number))
        {
            return number.ToString("0.############################", System.Globalization.CultureInfo.InvariantCulture);
        }

        return node?.ToJsonString() ?? "null";
    }

    private static void TryRemoveNullSchema(IList<IOpenApiSchema> schemas)
    {
        for (var i = schemas.Count - 1; i >= 0; i--)
        {
            if (schemas[i] is not OpenApiSchema { Type: { } type } member ||
                !type.HasFlag(JsonSchemaType.Null))
            {
                continue;
            }

            if (type == JsonSchemaType.Null)
            {
                // A lone null member is left in place, as an empty anyOf/oneOf is not valid.
                if (schemas.Count > 1)
                {
                    schemas.RemoveAt(i);
                }
            }
            else
            {
                // The member permits other types too, so only the null flag is cleared.
                member.Type = type & ~JsonSchemaType.Null;
            }
        }
    }

    private static JsonSchemaType FromDataType(DataType dataType) =>
       Enum.Parse<JsonSchemaType>(dataType.ToString());
}
