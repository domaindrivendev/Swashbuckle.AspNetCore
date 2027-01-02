using Microsoft.OpenApi;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;
using Swashbuckle.AspNetCore.SwaggerGen;
using Swashbuckle.AspNetCore.TestSupport;

namespace Swashbuckle.AspNetCore.Newtonsoft.Test;

public static class NewtonsoftDataContractResolverTests
{
    [Theory]
    [InlineData(typeof(int))]
    [InlineData(typeof(IntEnum))]
    [InlineData(typeof(int[]))]
    [InlineData(typeof(Dictionary<IntEnum, string>))]
    [InlineData(typeof(ComplexType))]
    public static void GetDataContractForType_ReturnsSameContract_ForSameType(Type type)
    {
        var subject = new NewtonsoftDataContractResolver(new JsonSerializerSettings());

        var first = subject.GetDataContractForType(type);
        var second = subject.GetDataContractForType(type);

        Assert.Same(first, second);
    }

    [Fact]
    public static void GenerateSchema_ReusesDataContracts_BetweenGenerators()
    {
        var contractResolver = new RecordingContractResolver();
        var resolver = new NewtonsoftDataContractResolver(new JsonSerializerSettings() { ContractResolver = contractResolver });

        var first = new SchemaRepository();
        var second = new SchemaRepository();

        new SchemaGenerator(new SchemaGeneratorOptions(), resolver).GenerateSchema(typeof(ComplexType), first);

        Assert.Contains(typeof(ComplexType), contractResolver.ResolvedTypes);
        contractResolver.ResolvedTypes.Clear();

        new SchemaGenerator(new SchemaGeneratorOptions(), resolver).GenerateSchema(typeof(ComplexType), second);

        Assert.DoesNotContain(typeof(ComplexType), contractResolver.ResolvedTypes);
        Assert.Equal(first.Schemas.Keys, second.Schemas.Keys);
        Assert.Equal(first.Schemas[nameof(ComplexType)].Properties.Keys, second.Schemas[nameof(ComplexType)].Properties.Keys);
    }

    [Fact]
    public static void GenerateSchema_IsConsistent_WhenSettingsAreChangedBetweenDocuments()
    {
        var settings = new JsonSerializerSettings();
        var resolver = new NewtonsoftDataContractResolver(settings);

        var first = GenerateEnumSchema(resolver);

        settings.Converters.Add(new StringEnumConverter());

        var second = GenerateEnumSchema(resolver);

        Assert.Equal(JsonSchemaType.Integer, first.Type);
        Assert.Equal(["2", "4", "8"], first.Enum.Select((p) => p.ToJsonString()));
        Assert.Equal(first.Type, second.Type);
        Assert.Equal(first.Enum.Select((p) => p.ToJsonString()), second.Enum.Select((p) => p.ToJsonString()));

        static IOpenApiSchema GenerateEnumSchema(NewtonsoftDataContractResolver resolver)
        {
            var schemaRepository = new SchemaRepository();
            new SchemaGenerator(new SchemaGeneratorOptions(), resolver).GenerateSchema(typeof(IntEnum), schemaRepository);
            return schemaRepository.Schemas[nameof(IntEnum)];
        }
    }

    private sealed class RecordingContractResolver : DefaultContractResolver
    {
        public List<Type> ResolvedTypes { get; } = [];

        public override JsonContract ResolveContract(Type type)
        {
            ResolvedTypes.Add(type);
            return base.ResolveContract(type);
        }
    }
}
