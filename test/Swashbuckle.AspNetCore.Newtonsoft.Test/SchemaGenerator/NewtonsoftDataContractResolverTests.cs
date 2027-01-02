using Newtonsoft.Json;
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
