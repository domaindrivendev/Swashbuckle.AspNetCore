using System.Text.Json;
using Swashbuckle.AspNetCore.TestSupport;

namespace Swashbuckle.AspNetCore.SwaggerGen.Test;

public static class JsonSerializerDataContractResolverTests
{
    [Theory]
    [InlineData(typeof(int))]
    [InlineData(typeof(IntEnum))]
    [InlineData(typeof(int[]))]
    [InlineData(typeof(Dictionary<IntEnum, string>))]
    [InlineData(typeof(ComplexType))]
    public static void GetDataContractForType_ReturnsSameContract_ForSameType(Type type)
    {
        var subject = new JsonSerializerDataContractResolver(new JsonSerializerOptions());

        var first = subject.GetDataContractForType(type);
        var second = subject.GetDataContractForType(type);

        Assert.Same(first, second);
    }

    [Fact]
    public static void GetDataContractForType_DoesNotShareContracts_BetweenResolvers()
    {
        var camelCase = new JsonSerializerDataContractResolver(new JsonSerializerOptions() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        var snakeCase = new JsonSerializerDataContractResolver(new JsonSerializerOptions() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower });

        Assert.Contains(camelCase.GetDataContractForType(typeof(ComplexType)).ObjectProperties, (p) => p.Name == "property1");
        Assert.Contains(snakeCase.GetDataContractForType(typeof(ComplexType)).ObjectProperties, (p) => p.Name == "property1");
        Assert.NotSame(
            camelCase.GetDataContractForType(typeof(ComplexType)),
            snakeCase.GetDataContractForType(typeof(ComplexType)));
    }

    [Fact]
    public static void GenerateSchema_ReusesDataContracts_BetweenGenerators()
    {
        var namingPolicy = new CountingNamingPolicy();
        var serializerOptions = new JsonSerializerOptions() { PropertyNamingPolicy = namingPolicy };
        serializerOptions.MakeReadOnly(populateMissingResolver: true);

        var resolver = new JsonSerializerDataContractResolver(serializerOptions);

        var first = new SchemaRepository();
        var second = new SchemaRepository();

        new SchemaGenerator(new SchemaGeneratorOptions(), resolver).GenerateSchema(typeof(ComplexType), first);

        var count = namingPolicy.Count;
        Assert.NotEqual(0, count);

        new SchemaGenerator(new SchemaGeneratorOptions(), resolver).GenerateSchema(typeof(ComplexType), second);

        Assert.Equal(count, namingPolicy.Count);
        Assert.Equal(first.Schemas.Keys, second.Schemas.Keys);
        Assert.Equal(first.Schemas[nameof(ComplexType)].Properties.Keys, second.Schemas[nameof(ComplexType)].Properties.Keys);
    }

    private sealed class CountingNamingPolicy : JsonNamingPolicy
    {
        public int Count { get; private set; }

        public override string ConvertName(string name)
        {
            Count++;
            return name;
        }
    }
}
