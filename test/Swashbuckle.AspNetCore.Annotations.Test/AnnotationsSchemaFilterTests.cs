using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;
using Xunit;

namespace Swashbuckle.AspNetCore.Annotations.Test;

public class AnnotationsSchemaFilterTests
{
    [Theory]
    [InlineData(typeof(SwaggerAnnotatedType))]
    [InlineData(typeof(SwaggerAnnotatedStruct))]
    public void Apply_EnrichesSchemaMetadata_IfTypeDecoratedWithSwaggerSchemaAttribute(Type type)
    {
        var schema = new OpenApiSchema();
        var context = new SchemaFilterContext(type: type, schemaGenerator: null, schemaRepository: null);

        Subject().Apply(schema, context);

        Assert.Equal($"Description for {type.Name}", schema.Description);
        Assert.Equal(["StringWithSwaggerSchemaAttribute"], schema.Required);
        Assert.Equal($"Title for {type.Name}", schema.Title);
    }

    [Fact]
    public void Apply_EnrichesSchemaMetadata_IfParameterDecoratedWithSwaggerSchemaAttribute()
    {
        var schema = new OpenApiSchema();
        var parameterInfo = typeof(FakeControllerWithSwaggerAnnotations)
            .GetMethod(nameof(FakeControllerWithSwaggerAnnotations.ActionWithSwaggerSchemaAttribute))
            .GetParameters()[0];
        var context = new SchemaFilterContext(
            type: parameterInfo.ParameterType,
            schemaGenerator: null,
            schemaRepository: null,
            parameterInfo: parameterInfo);

        Subject().Apply(schema, context);

        Assert.Equal($"Description for param", schema.Description);
        Assert.Equal("date", schema.Format);
    }

    [Theory]
    [InlineData(typeof(SwaggerAnnotatedType), nameof(SwaggerAnnotatedType.StringWithSwaggerSchemaAttribute), true, true, false)]
    [InlineData(typeof(SwaggerAnnotatedStruct), nameof(SwaggerAnnotatedStruct.StringWithSwaggerSchemaAttribute), true, true, false)]
    public void Apply_EnrichesSchemaMetadata_IfPropertyDecoratedWithSwaggerSchemaAttribute(
        Type declaringType,
        string propertyName,
        bool expectedReadOnly,
        bool expectedWriteOnly,
        bool expectedNullable)
    {
        var schema = new OpenApiSchema { Type = JsonSchemaType.Null };
        var propertyInfo = declaringType
            .GetProperty(propertyName);
        var context = new SchemaFilterContext(
            type: propertyInfo.PropertyType,
            schemaGenerator: null,
            schemaRepository: null,
            memberInfo: propertyInfo);

        Subject().Apply(schema, context);

        Assert.Equal($"Description for {propertyName}", schema.Description);
        Assert.Equal("date", schema.Format);
        Assert.Equal(expectedReadOnly, schema.ReadOnly);
        Assert.Equal(expectedWriteOnly, schema.WriteOnly);
        Assert.Equal(expectedNullable, schema.Type.Value.HasFlag(JsonSchemaType.Null));
    }

    [Fact]
    public void Apply_DoesNotModifyFlags_IfNotSpecifiedWithSwaggerSchemaAttribute()
    {
        var schema = new OpenApiSchema { ReadOnly = true, WriteOnly = true, Type = JsonSchemaType.Null };
        var propertyInfo = typeof(SwaggerAnnotatedType)
            .GetProperty(nameof(SwaggerAnnotatedType.StringWithSwaggerSchemaAttributeDescriptionOnly));
        var context = new SchemaFilterContext(
            type: propertyInfo.PropertyType,
            schemaGenerator: null,
            schemaRepository: null,
            memberInfo: propertyInfo);

        Subject().Apply(schema, context);

        Assert.True(schema.ReadOnly);
        Assert.True(schema.WriteOnly);
        Assert.True(schema.Type.Value.HasFlag(JsonSchemaType.Null));
    }

    [Fact]
    public void Apply_AddsNullSchema_IfNullableSchemaHasAnyOf()
    {
        var schema = new OpenApiSchema
        {
            AnyOf =
            [
                new OpenApiSchema { Type = JsonSchemaTypes.String }
            ]
        };

        Subject().Apply(schema, ContextForProperty(nameof(TypeWithNullableComposedSchemas.AnyOfProperty)));

        Assert.Null(schema.Type);
        Assert.NotNull(schema.AnyOf);
        Assert.Equal(2, schema.AnyOf.Count);
        Assert.Contains(schema.AnyOf, s => s.Type == JsonSchemaType.Null);
    }

    [Fact]
    public void Apply_AddsNullSchema_IfNullableSchemaHasOneOf()
    {
        var schema = new OpenApiSchema
        {
            OneOf =
            [
                new OpenApiSchema { Type = JsonSchemaTypes.String }
            ]
        };

        Subject().Apply(schema, ContextForProperty(nameof(TypeWithNullableComposedSchemas.OneOfProperty)));

        Assert.Null(schema.Type);
        Assert.NotNull(schema.OneOf);
        Assert.Equal(2, schema.OneOf.Count);
        Assert.Contains(schema.OneOf, s => s.Type == JsonSchemaType.Null);
    }

    [Fact]
    public void Apply_DoesNotAddNullSchema_IfNullableSchemaAnyOfAlreadyAllowsNull()
    {
        var schema = new OpenApiSchema
        {
            AnyOf =
            [
                new OpenApiSchema { Type = JsonSchemaTypes.String },
                new OpenApiSchema { Type = JsonSchemaType.Null },
            ]
        };

        Subject().Apply(schema, ContextForProperty(nameof(TypeWithNullableComposedSchemas.AnyOfProperty)));

        Assert.NotNull(schema.AnyOf);
        Assert.Equal(2, schema.AnyOf.Count);
        Assert.Single(schema.AnyOf, s => s.Type == JsonSchemaType.Null);
    }

    [Fact]
    public void Apply_DoesNotAddNullSchema_IfNullableSchemaOneOfAlreadyAllowsNull()
    {
        var schema = new OpenApiSchema
        {
            OneOf =
            [
                new OpenApiSchema { Type = JsonSchemaTypes.String },
                new OpenApiSchema { Type = JsonSchemaType.Null },
            ]
        };

        Subject().Apply(schema, ContextForProperty(nameof(TypeWithNullableComposedSchemas.OneOfProperty)));

        Assert.NotNull(schema.OneOf);
        Assert.Equal(2, schema.OneOf.Count);
        Assert.Single(schema.OneOf, s => s.Type == JsonSchemaType.Null);
    }

    [Fact]
    public void Apply_PreservesAllOf_IfNullableSchemaHasAllOf()
    {
        var schema = new OpenApiSchema
        {
            AllOf =
            [
                new OpenApiSchema { Type = JsonSchemaTypes.String }
            ]
        };

        Subject().Apply(schema, ContextForProperty(nameof(TypeWithNullableComposedSchemas.AllOfProperty)));

        // The composition is left intact: wrapping it in an anyOf would stop client
        // generators resolving the $ref once serialized as OpenAPI 3.0.
        Assert.Null(schema.AnyOf);
        Assert.NotNull(schema.AllOf);
        Assert.Single(schema.AllOf);
        Assert.True(schema.Type.HasValue);
        Assert.True(schema.Type.Value.HasFlag(JsonSchemaType.Null));
    }

    [Fact]
    public void Apply_RemovesNullSchema_IfNonNullableSchemaHasAnyOf()
    {
        var schema = new OpenApiSchema
        {
            AnyOf =
            [
                new OpenApiSchema { Type = JsonSchemaTypes.String },
                new OpenApiSchema { Type = JsonSchemaType.Null },
            ]
        };

        Subject().Apply(schema, ContextForProperty(typeof(TypeWithNonNullableComposedSchemas), nameof(TypeWithNonNullableComposedSchemas.AnyOfProperty)));

        // The mirror image of Apply_AddsNullSchema_IfNullableSchemaHasAnyOf: nullability is
        // expressed as a member of the composition, so that is where it is removed from.
        Assert.NotNull(schema.AnyOf);
        Assert.Single(schema.AnyOf);
        Assert.DoesNotContain(schema.AnyOf, s => s.Type == JsonSchemaType.Null);
    }

    [Fact]
    public void Apply_RemovesNullSchema_IfNonNullableSchemaHasOneOf()
    {
        var schema = new OpenApiSchema
        {
            OneOf =
            [
                new OpenApiSchema { Type = JsonSchemaTypes.String },
                new OpenApiSchema { Type = JsonSchemaType.Null },
            ]
        };

        Subject().Apply(schema, ContextForProperty(typeof(TypeWithNonNullableComposedSchemas), nameof(TypeWithNonNullableComposedSchemas.OneOfProperty)));

        Assert.NotNull(schema.OneOf);
        Assert.Single(schema.OneOf);
        Assert.DoesNotContain(schema.OneOf, s => s.Type == JsonSchemaType.Null);
    }

    [Fact]
    public void Apply_ClearsNullFlag_IfNonNullableSchemaAnyOfMemberAllowsOtherTypes()
    {
        var schema = new OpenApiSchema
        {
            AnyOf =
            [
                new OpenApiSchema { Type = JsonSchemaTypes.String | JsonSchemaType.Null },
            ]
        };

        Subject().Apply(schema, ContextForProperty(typeof(TypeWithNonNullableComposedSchemas), nameof(TypeWithNonNullableComposedSchemas.AnyOfProperty)));

        // The member is not removed, as that would discard the other types it permits.
        Assert.NotNull(schema.AnyOf);
        Assert.Single(schema.AnyOf);
        Assert.Equal(JsonSchemaTypes.String, schema.AnyOf[0].Type);
    }

    [Fact]
    public void Apply_PreservesLoneNullSchema_IfNonNullableSchemaAnyOfOnlyAllowsNull()
    {
        var schema = new OpenApiSchema
        {
            AnyOf =
            [
                new OpenApiSchema { Type = JsonSchemaType.Null },
            ]
        };

        Subject().Apply(schema, ContextForProperty(typeof(TypeWithNonNullableComposedSchemas), nameof(TypeWithNonNullableComposedSchemas.AnyOfProperty)));

        // Removing the only member would emit an empty anyOf, which is not valid.
        Assert.NotNull(schema.AnyOf);
        Assert.Single(schema.AnyOf);
        Assert.Equal(JsonSchemaType.Null, schema.AnyOf[0].Type);
    }

    [Fact]
    public void Apply_RemovesNullFlagFromType_IfNonNullableSchemaHasAllOf()
    {
        var schema = new OpenApiSchema
        {
            Type = JsonSchemaTypes.String | JsonSchemaType.Null,
            AllOf =
            [
                new OpenApiSchema { Type = JsonSchemaTypes.String }
            ]
        };

        Subject().Apply(schema, ContextForProperty(typeof(TypeWithNonNullableComposedSchemas), nameof(TypeWithNonNullableComposedSchemas.AllOfProperty)));

        // An allOf records its nullability on "type", so that is where it is removed from.
        Assert.NotNull(schema.AllOf);
        Assert.Single(schema.AllOf);
        Assert.Equal(JsonSchemaTypes.String, schema.Type);
    }

    [Theory]
    [InlineData(typeof(SwaggerAnnotatedType))]
    [InlineData(typeof(SwaggerAnnotatedStruct))]
    public void Apply_DelegatesToSpecifiedFilter_IfTypeDecoratedWithFilterAttribute(Type type)
    {
        var schema = new OpenApiSchema();
        var context = new SchemaFilterContext(type: type, schemaGenerator: null, schemaRepository: null);

        Subject().Apply(schema, context);

        Assert.NotEmpty(schema.Extensions);
    }

    [Fact]
    public void Apply_ResolvesScopedServicesForSpecifiedFilter_IfTypeDecoratedWithFilterAttribute()
    {
        using var serviceProvider = new ServiceCollection()
            .AddScoped<ScopedService>()
            .BuildServiceProvider(validateScopes: true);

        var schema = new OpenApiSchema();
        var context = new SchemaFilterContext(
            type: typeof(TypeWithScopedServiceSchemaFilter),
            schemaGenerator: null,
            schemaRepository: null);

        var subject = new AnnotationsSchemaFilter(serviceProvider);

        subject.Apply(schema, context);

        Assert.Equal("Disposed: False", schema.Description);
    }

    [Fact]
    public void Apply_DisposesScopedServicesForSpecifiedFilter_AfterFilterIsApplied()
    {
        var services = new List<ScopedService>();

        using var serviceProvider = new ServiceCollection()
            .AddScoped((_) =>
            {
                var service = new ScopedService();
                services.Add(service);
                return service;
            })
            .BuildServiceProvider(validateScopes: true);

        var context = new SchemaFilterContext(
            type: typeof(TypeWithScopedServiceSchemaFilter),
            schemaGenerator: null,
            schemaRepository: null);

        var subject = new AnnotationsSchemaFilter(serviceProvider);

        subject.Apply(new OpenApiSchema(), context);
        subject.Apply(new OpenApiSchema(), context);

        Assert.Equal(2, services.Count);
        Assert.All(services, (service) => Assert.True(service.IsDisposed));
    }

    [Theory]
    [InlineData(ServiceLifetime.Scoped)]
    [InlineData(ServiceLifetime.Transient)]
    public async Task Apply_DisposesAsyncDisposableServicesForSpecifiedFilter_AfterFilterIsApplied(ServiceLifetime lifetime)
    {
        AsyncDisposableService service = null;

        IServiceCollection services = new ServiceCollection();
        services.Add(new ServiceDescriptor(
            typeof(AsyncDisposableService),
            (_) => service = new AsyncDisposableService(),
            lifetime));

        await using var serviceProvider = services.BuildServiceProvider(validateScopes: true);

        var schema = new OpenApiSchema();
        var context = new SchemaFilterContext(
            type: typeof(TypeWithAsyncDisposableServiceSchemaFilter),
            schemaGenerator: null,
            schemaRepository: null);

        var subject = new AnnotationsSchemaFilter(serviceProvider);

        subject.Apply(schema, context);

        Assert.Equal("Disposed: False", schema.Description);
        Assert.NotNull(service);
        Assert.True(service.IsDisposed);
    }

    [Fact]
    public async Task Apply_DoesNotDeadlock_IfCalledFromSingleThreadedSynchronizationContext()
    {
        await using var serviceProvider = new ServiceCollection()
            .AddScoped<AsyncDisposableService>()
            .BuildServiceProvider(validateScopes: true);

        var context = new SchemaFilterContext(
            type: typeof(TypeWithAsyncDisposableServiceSchemaFilter),
            schemaGenerator: null,
            schemaRepository: null);

        var subject = new AnnotationsSchemaFilter(serviceProvider);

        var apply = Task.Run(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new BlockedSynchronizationContext());

            try
            {
                subject.Apply(new OpenApiSchema(), context);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(null);
            }
        }, TestContext.Current.CancellationToken);

        await apply.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    private static SchemaFilterContext ContextForProperty(string propertyName)
        => ContextForProperty(typeof(TypeWithNullableComposedSchemas), propertyName);

    private static SchemaFilterContext ContextForProperty(Type declaringType, string propertyName)
    {
        var propertyInfo = declaringType.GetProperty(propertyName);
        return new SchemaFilterContext(
            type: propertyInfo.PropertyType,
            schemaGenerator: null,
            schemaRepository: null,
            memberInfo: propertyInfo);
    }

    private class TypeWithNullableComposedSchemas
    {
        [SwaggerSchema(Nullable = true)]
        public object AnyOfProperty { get; set; }

        [SwaggerSchema(Nullable = true)]
        public object OneOfProperty { get; set; }

        [SwaggerSchema(Nullable = true)]
        public object AllOfProperty { get; set; }
    }

    private class TypeWithNonNullableComposedSchemas
    {
        [SwaggerSchema(Nullable = false)]
        public object AnyOfProperty { get; set; }

        [SwaggerSchema(Nullable = false)]
        public object OneOfProperty { get; set; }

        [SwaggerSchema(Nullable = false)]
        public object AllOfProperty { get; set; }
    }

    [SwaggerSchemaFilter(typeof(ScopedServiceSchemaFilter))]
    private class TypeWithScopedServiceSchemaFilter;

    private class ScopedServiceSchemaFilter(ScopedService service) : ISchemaFilter
    {
        public void Apply(IOpenApiSchema schema, SchemaFilterContext context)
            => schema.Description = $"Disposed: {service.IsDisposed}";
    }

    private sealed class ScopedService : IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }

    [SwaggerSchemaFilter(typeof(AsyncDisposableServiceSchemaFilter))]
    private class TypeWithAsyncDisposableServiceSchemaFilter;

    private class AsyncDisposableServiceSchemaFilter(AsyncDisposableService service) : ISchemaFilter
    {
        public void Apply(IOpenApiSchema schema, SchemaFilterContext context)
            => schema.Description = $"Disposed: {service.IsDisposed}";
    }

    private sealed class AsyncDisposableService : IAsyncDisposable
    {
        public bool IsDisposed { get; private set; }

        public async ValueTask DisposeAsync()
        {
            await Task.Yield();
            IsDisposed = true;
        }
    }

    // Simulates a context whose only thread is blocked by the caller, so any work posted to it never runs
    private sealed class BlockedSynchronizationContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object state)
        {
        }
    }

    private static AnnotationsSchemaFilter Subject()
    {
        // A service provider is required from .NET 8 onwards.
        // See https://learn.microsoft.com/dotnet/core/compatibility/extensions/8.0/activatorutilities-createinstance-null-provider.
        var serviceProvider = new ServiceCollection().BuildServiceProvider();
        return new AnnotationsSchemaFilter(serviceProvider);
    }
}
