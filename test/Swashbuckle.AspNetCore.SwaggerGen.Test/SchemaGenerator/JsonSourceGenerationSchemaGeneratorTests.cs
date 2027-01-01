using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.OpenApi;

namespace Swashbuckle.AspNetCore.SwaggerGen.Test;

public class JsonSourceGenerationSchemaGeneratorTests
{
    [Fact]
    public void GenerateSchema_GeneratesEnumValues_ForIntegerEnumResolvedBySourceGeneration()
    {
        var schema = GenerateSchemaFor(typeof(SourceGeneratedTimeRange));

        Assert.Equal(JsonSchemaTypes.Integer, schema.Type);
        Assert.Equal(["0", "1", "2"], schema.Enum.Select((p) => p.ToJsonString()));
    }

    [Fact]
    public void GenerateSchema_GeneratesEnumValues_ForNullableIntegerEnumResolvedBySourceGeneration()
    {
        var schema = GenerateSchemaFor(typeof(SourceGeneratedTimeRange?));

        Assert.Equal(JsonSchemaTypes.Integer, schema.Type);
        Assert.Equal(["0", "1", "2"], schema.Enum.Select((p) => p.ToJsonString()));
    }

    [Fact]
    public void GenerateSchema_GeneratesEnumValues_ForStringEnumResolvedBySourceGeneration()
    {
        var schema = GenerateSchemaFor(typeof(SourceGeneratedLevel));

        Assert.Equal(JsonSchemaTypes.String, schema.Type);
        Assert.Equal(["\"Low\"", "\"High\""], schema.Enum.Select((p) => p.ToJsonString()));
    }

    [Fact]
    public void GenerateSchema_GeneratesEnumValues_ForEnumPropertyResolvedBySourceGeneration()
    {
        var repository = new SchemaRepository();

        Subject().GenerateSchema(typeof(SourceGeneratedForecast), repository);

        var schema = Assert.IsType<OpenApiSchema>(repository.Schemas[nameof(SourceGeneratedTimeRange)]);

        Assert.Equal(JsonSchemaTypes.Integer, schema.Type);
        Assert.Equal(["0", "1", "2"], schema.Enum.Select((p) => p.ToJsonString()));
    }

    [Fact]
    public void GenerateSchema_UsesNullableEnumConverter_WhenNullableMetadataIsAvailable()
    {
        var serializerOptions = new JsonSerializerOptions()
        {
            TypeInfoResolver = NullableSourceGenerationContext.Default,
            Converters = { new PrefixedNullableLevelConverter() },
        };

        var generatorOptions = new SchemaGeneratorOptions();
        var subject = new SchemaGenerator(generatorOptions, new JsonSerializerDataContractResolver(serializerOptions, generatorOptions));
        var repository = new SchemaRepository();

        subject.GenerateSchema(typeof(SourceGeneratedLevel?), repository);

        var schema = Assert.IsType<OpenApiSchema>(repository.Schemas[nameof(SourceGeneratedLevel)]);

        Assert.Equal(JsonSchemaTypes.String, schema.Type);
        Assert.Equal(["\"nullable-Low\"", "\"nullable-High\""], schema.Enum.Select((p) => p.ToJsonString()));
    }

    [Fact]
    public void GenerateSchema_UsesNullableEnumConverter_WithDefaultSerializerOptions()
    {
        var serializerOptions = new JsonSerializerOptions()
        {
            Converters = { new PrefixedNullableLevelConverter() },
        };

        var generatorOptions = new SchemaGeneratorOptions();
        var subject = new SchemaGenerator(generatorOptions, new JsonSerializerDataContractResolver(serializerOptions, generatorOptions));
        var repository = new SchemaRepository();

        subject.GenerateSchema(typeof(SourceGeneratedLevel?), repository);

        var schema = Assert.IsType<OpenApiSchema>(repository.Schemas[nameof(SourceGeneratedLevel)]);

        Assert.Equal(JsonSchemaTypes.String, schema.Type);
        Assert.Equal(["\"nullable-Low\"", "\"nullable-High\""], schema.Enum.Select((p) => p.ToJsonString()));
    }

    [Fact]
    public void GenerateSchema_GeneratesObjectSchema_ForTypeWithoutSourceGeneratedMetadata()
    {
        var schema = GenerateSchemaFor(typeof(TypeWithoutSourceGeneratedMetadata));

        Assert.Equal(JsonSchemaTypes.Object, schema.Type);
        Assert.Equal(["Id", "Name"], schema.Properties.Keys);
        Assert.Null(schema.AnyOf);
    }

    [Theory]
    [InlineData(typeof(SourceGeneratedTimeRange?))]
    [InlineData(typeof(TypeWithoutSourceGeneratedMetadata))]
    public void GenerateSchema_DoesNotThrowInternally_WhenMetadataIsNotAvailable(Type type)
    {
        var threadId = Environment.CurrentManagedThreadId;
        var exceptions = new List<Exception>();

        // The event is raised on the thread that throws, including for exceptions that are caught
        void OnFirstChanceException(object sender, FirstChanceExceptionEventArgs args)
        {
            if (Environment.CurrentManagedThreadId == threadId)
            {
                exceptions.Add(args.Exception);
            }
        }

        AppDomain.CurrentDomain.FirstChanceException += OnFirstChanceException;

        try
        {
            GenerateSchemaFor(type);
        }
        finally
        {
            AppDomain.CurrentDomain.FirstChanceException -= OnFirstChanceException;
        }

        Assert.Empty(exceptions);
    }

    [Fact]
    public void GenerateSchema_GeneratesObjectSchema_ForTypeWithInvalidMetadata()
    {
        var serializerOptions = new JsonSerializerOptions()
        {
            TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        };

        // Requesting the metadata throws, even when checking if it is available
        Assert.Throws<InvalidOperationException>(() => serializerOptions.TryGetTypeInfo(typeof(TypeWithInvalidMetadata), out _));

        var generatorOptions = new SchemaGeneratorOptions();
        var subject = new SchemaGenerator(generatorOptions, new JsonSerializerDataContractResolver(serializerOptions, generatorOptions));
        var repository = new SchemaRepository();

        subject.GenerateSchema(typeof(TypeWithInvalidMetadata), repository);

        var schema = Assert.IsType<OpenApiSchema>(repository.Schemas[nameof(TypeWithInvalidMetadata)]);

        Assert.Equal(JsonSchemaTypes.Object, schema.Type);
        Assert.Equal(["Value"], schema.Properties.Keys);
    }

    [Fact]
    public void GenerateSchema_GeneratesEnumValues_WhenResolverThrowsForNullableEnum()
    {
        var serializerOptions = new JsonSerializerOptions()
        {
            TypeInfoResolver = new NullableNotSupportedResolver(),
        };

        var generatorOptions = new SchemaGeneratorOptions();
        var subject = new SchemaGenerator(generatorOptions, new JsonSerializerDataContractResolver(serializerOptions, generatorOptions));
        var repository = new SchemaRepository();

        subject.GenerateSchema(typeof(SourceGeneratedLevel?), repository);

        var schema = Assert.IsType<OpenApiSchema>(repository.Schemas[nameof(SourceGeneratedLevel)]);

        Assert.Equal(JsonSchemaTypes.String, schema.Type);
        Assert.Equal(["\"Low\"", "\"High\""], schema.Enum.Select((p) => p.ToJsonString()));
    }

    private static OpenApiSchema GenerateSchemaFor(Type type)
    {
        var repository = new SchemaRepository();

        Subject().GenerateSchema(type, repository);

        var name = (Nullable.GetUnderlyingType(type) ?? type).Name;

        return Assert.IsType<OpenApiSchema>(repository.Schemas[name]);
    }

    private static SchemaGenerator Subject()
    {
        // Reproduces an application that has disabled reflection-based serialization
        // by only resolving JSON metadata through a source-generated context.
        var serializerOptions = new JsonSerializerOptions()
        {
            TypeInfoResolver = SourceGenerationContext.Default,
        };

        var generatorOptions = new SchemaGeneratorOptions();

        return new SchemaGenerator(generatorOptions, new JsonSerializerDataContractResolver(serializerOptions, generatorOptions));
    }
}

public enum SourceGeneratedTimeRange
{
    Daily,
    Weekly,
    Monthly,
}

[JsonConverter(typeof(JsonStringEnumConverter<SourceGeneratedLevel>))]
public enum SourceGeneratedLevel
{
    Low,
    High,
}

public class SourceGeneratedForecast
{
    public SourceGeneratedTimeRange Range { get; set; }

    public int TemperatureC { get; set; }
}

public class TypeWithoutSourceGeneratedMetadata
{
    public int Id { get; set; }

    public string Name { get; set; }
}

public class TypeWithInvalidMetadata
{
    [JsonConverter(typeof(PrefixedNullableLevelConverter))]
    public string Value { get; set; }
}

public sealed class NullableNotSupportedResolver : IJsonTypeInfoResolver
{
    public JsonTypeInfo GetTypeInfo(Type type, JsonSerializerOptions options)
    {
        if (Nullable.GetUnderlyingType(type) is not null)
        {
            throw new NotSupportedException($"{type} is not supported.");
        }

        return ((IJsonTypeInfoResolver)SourceGenerationContext.Default).GetTypeInfo(type, options);
    }
}

public sealed class PrefixedNullableLevelConverter : JsonConverter<SourceGeneratedLevel?>
{
    public override SourceGeneratedLevel? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => throw new NotSupportedException();

    public override void Write(Utf8JsonWriter writer, SourceGeneratedLevel? value, JsonSerializerOptions options)
        => writer.WriteStringValue($"nullable-{value}");
}

[JsonSerializable(typeof(SourceGeneratedTimeRange))]
[JsonSerializable(typeof(SourceGeneratedLevel))]
[JsonSerializable(typeof(SourceGeneratedForecast))]
internal sealed partial class SourceGenerationContext : JsonSerializerContext;

[JsonSerializable(typeof(SourceGeneratedLevel))]
[JsonSerializable(typeof(SourceGeneratedLevel?))]
internal sealed partial class NullableSourceGenerationContext : JsonSerializerContext;
