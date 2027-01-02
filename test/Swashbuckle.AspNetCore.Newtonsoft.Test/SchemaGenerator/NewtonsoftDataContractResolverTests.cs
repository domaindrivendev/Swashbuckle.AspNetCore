using System.ComponentModel;
using Microsoft.OpenApi;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;
using Swashbuckle.AspNetCore.SwaggerGen;
using Swashbuckle.AspNetCore.TestSupport;

namespace Swashbuckle.AspNetCore.Newtonsoft.Test;

[Collection(nameof(JsonDefaultSettingsCollection))]
public static class NewtonsoftDataContractResolverTests
{
    [Theory]
    [InlineData(typeof(int))]
    [InlineData(typeof(int[]))]
    [InlineData(typeof(Dictionary<string, int>))]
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
    }

    [Fact]
    public static void GenerateSchema_IsConsistent_WhenDefaultSettingsAreChangedBetweenDocuments()
    {
        var originalSettings = JsonConvert.DefaultSettings;

        try
        {
            JsonConvert.DefaultSettings = null;

            var resolver = new NewtonsoftDataContractResolver(new JsonSerializerSettings());

            var first = GenerateEnumSchema(resolver);

            JsonConvert.DefaultSettings = () => new JsonSerializerSettings() { Converters = [new StringEnumConverter()] };

            var second = GenerateEnumSchema(resolver);

            Assert.Equal(JsonSchemaType.Integer, first.Type);
            Assert.Equal(["2", "4", "8"], first.Enum.Select((p) => p.ToJsonString()));
            Assert.Equal(JsonSchemaType.String, second.Type);
            Assert.Equal(["\"Value2\"", "\"Value4\"", "\"Value8\""], second.Enum.Select((p) => p.ToJsonString()));
        }
        finally
        {
            JsonConvert.DefaultSettings = originalSettings;
        }
    }

    [Fact]
    public static void GenerateSchema_UsesDefaultSettings()
    {
        var originalSettings = JsonConvert.DefaultSettings;

        try
        {
            JsonConvert.DefaultSettings = () => new JsonSerializerSettings() { Converters = [new StringEnumConverter()] };

            var schema = GenerateEnumSchema(new NewtonsoftDataContractResolver(new JsonSerializerSettings()));

            Assert.Equal(JsonSchemaType.String, schema.Type);
            Assert.Equal(["\"Value2\"", "\"Value4\"", "\"Value8\""], schema.Enum.Select((p) => p.ToJsonString()));
        }
        finally
        {
            JsonConvert.DefaultSettings = originalSettings;
        }
    }

    [Fact]
    public static void GetDataContractForType_IsConsistent_WhenDefaultSettingsAreChangedForEnumKeys()
    {
        var originalSettings = JsonConvert.DefaultSettings;

        try
        {
            JsonConvert.DefaultSettings = () => new JsonSerializerSettings() { Converters = [new StringEnumConverter(new CamelCaseNamingStrategy())] };

            var resolver = new NewtonsoftDataContractResolver(new JsonSerializerSettings());

            Assert.Equal(["value2", "value4", "value8"], resolver.GetDataContractForType(typeof(Dictionary<IntEnum, string>)).DictionaryKeys);

            JsonConvert.DefaultSettings = null;

            Assert.Equal(["Value2", "Value4", "Value8"], resolver.GetDataContractForType(typeof(Dictionary<IntEnum, string>)).DictionaryKeys);
        }
        finally
        {
            JsonConvert.DefaultSettings = originalSettings;
        }
    }

    [Theory]
    [InlineData(PreserveReferencesHandling.All)]
    [InlineData(PreserveReferencesHandling.Arrays)]
    [InlineData(PreserveReferencesHandling.None)]
    public static void GenerateSchema_IsRepeatable_ForArrayDefaultValues(PreserveReferencesHandling preserveReferencesHandling)
    {
        var settings = new JsonSerializerSettings() { PreserveReferencesHandling = preserveReferencesHandling };
        var resolver = new NewtonsoftDataContractResolver(settings);

        var expected = JsonConvert.SerializeObject(new[] { "a", "b" }, settings);

        Assert.Equal(expected, GenerateDefaultValue(resolver));
        Assert.Equal(expected, GenerateDefaultValue(resolver));

        static string GenerateDefaultValue(NewtonsoftDataContractResolver resolver)
        {
            var schemaRepository = new SchemaRepository();
            new SchemaGenerator(new SchemaGeneratorOptions(), resolver).GenerateSchema(typeof(TypeWithArrayDefaultValue), schemaRepository);
            return schemaRepository.Schemas[nameof(TypeWithArrayDefaultValue)].Properties[nameof(TypeWithArrayDefaultValue.Values)].Default.ToJsonString();
        }
    }

    private static IOpenApiSchema GenerateEnumSchema(NewtonsoftDataContractResolver resolver)
    {
        var schemaRepository = new SchemaRepository();
        new SchemaGenerator(new SchemaGeneratorOptions(), resolver).GenerateSchema(typeof(IntEnum), schemaRepository);
        return schemaRepository.Schemas[nameof(IntEnum)];
    }

    private sealed class TypeWithArrayDefaultValue
    {
        [DefaultValue(new[] { "a", "b" })]
        public string[] Values { get; set; }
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
