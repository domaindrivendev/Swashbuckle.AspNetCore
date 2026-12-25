using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.Swagger;
using Swashbuckle.AspNetCore.SwaggerGen;
using Swashbuckle.AspNetCore.TestSupport;
using Xunit;

namespace Swashbuckle.AspNetCore.Annotations.Test;

public class AnnotationsDocumentFilterTests
{
    [Fact]
    public void Apply_CreatesMetadataForControllerNameTag_FromSwaggerTagAttribute()
    {
        var document = new OpenApiDocument();
        var apiDescription = ApiDescriptionFactory.Create<FakeControllerWithSwaggerAnnotations>(c => nameof(c.ActionWithNoAttributes));
        var filterContext = new DocumentFilterContext(
            apiDescriptions: [apiDescription],
            schemaGenerator: null,
            schemaRepository: null);

        Subject().Apply(document, filterContext);

        var tag = Assert.Single(document.Tags, t => t.Name == "FakeControllerWithSwaggerAnnotations");
        Assert.Equal("Description for FakeControllerWithSwaggerAnnotations", tag.Description);
        Assert.Equal("http://tempuri.org/", tag.ExternalDocs.Url.ToString());
    }

    [Fact]
    public void Apply_UsesCustomTagActionsBySelector_FromSwaggerGenOptions()
    {
        var document = new OpenApiDocument();
        var apiDescription = ApiDescriptionFactory.Create<FakeControllerWithSwaggerAnnotations>(
            c => nameof(c.ActionWithNoAttributes));
        var filterContext = new DocumentFilterContext(
            apiDescriptions: [apiDescription],
            schemaGenerator: null,
            schemaRepository: null);

        var filter = Subject(options => options.TagActionsBy(_ => ["CustomGroup", "SecondaryGroup"]));
        filter.Apply(document, filterContext);

        Assert.DoesNotContain(document.Tags, t => t.Name == nameof(FakeControllerWithSwaggerAnnotations));
        Assert.Equal(2, document.Tags.Count);

        var customGroup = Assert.Single(document.Tags, t => t.Name == "CustomGroup");
        Assert.Equal("Description for FakeControllerWithSwaggerAnnotations", customGroup.Description);
        Assert.Equal("http://tempuri.org/", customGroup.ExternalDocs.Url.ToString());

        var secondaryGroup = Assert.Single(document.Tags, t => t.Name == "SecondaryGroup");
        Assert.Equal("Description for FakeControllerWithSwaggerAnnotations", secondaryGroup.Description);
        Assert.Equal("http://tempuri.org/", secondaryGroup.ExternalDocs.Url.ToString());
    }

    [Fact]
    public void Apply_DoesNotOverwriteExistingTagMetadata()
    {
        var document = new OpenApiDocument
        {
            Tags = new HashSet<OpenApiTag>
            {
                null,
                new() { Name = "CustomGroup" },
                new()
                {
                    Name = "SecondaryGroup",
                    Description = "Existing description",
                    ExternalDocs = new OpenApiExternalDocs { Url = new("https://existing.example.com/") },
                },
            },
        };

        var apiDescription = ApiDescriptionFactory.Create<FakeControllerWithSwaggerAnnotations>(
            c => nameof(c.ActionWithNoAttributes));
        var filterContext = new DocumentFilterContext(
            apiDescriptions: [apiDescription],
            schemaGenerator: null,
            schemaRepository: null);

        var filter = Subject(options => options.TagActionsBy(_ => ["CustomGroup", "SecondaryGroup"]));
        filter.Apply(document, filterContext);

        var customGroup = Assert.Single(document.Tags, t => t?.Name == "CustomGroup");
        Assert.Equal("Description for FakeControllerWithSwaggerAnnotations", customGroup.Description);
        Assert.Equal("http://tempuri.org/", customGroup.ExternalDocs.Url.ToString());

        var secondaryGroup = Assert.Single(document.Tags, t => t?.Name == "SecondaryGroup");
        Assert.Equal("Existing description", secondaryGroup.Description);
        Assert.Equal("https://existing.example.com/", secondaryGroup.ExternalDocs.Url.ToString());
    }

    [Fact]
    public void Apply_SkipsNullAndEmptyTagNames()
    {
        var document = new OpenApiDocument();
        var apiDescription = ApiDescriptionFactory.Create<DescriptionOnlyTaggedController>(c => nameof(c.Get));
        var filterContext = new DocumentFilterContext(
            apiDescriptions: [apiDescription],
            schemaGenerator: null,
            schemaRepository: null);

        var filter = Subject(options => options.TagActionsBy(_ => [null, string.Empty, "Catalog"]));
        filter.Apply(document, filterContext);

        var tag = Assert.Single(document.Tags);
        Assert.Equal("Catalog", tag.Name);
        Assert.Equal("Catalog items operations", tag.Description);
        Assert.Null(tag.ExternalDocs);
    }

    [Fact]
    public void Apply_IgnoresUnannotatedControllersAndNonControllerEndpoints()
    {
        var document = new OpenApiDocument();
        var unannotatedControllerAction = ApiDescriptionFactory.Create<UnannotatedController>(c => nameof(c.Get));
        var nonControllerEndpoint = new ApiDescription
        {
            ActionDescriptor = new ActionDescriptor(),
            HttpMethod = "GET",
            RelativePath = "minimal",
        };

        var filterContext = new DocumentFilterContext(
            apiDescriptions: [unannotatedControllerAction, nonControllerEndpoint],
            schemaGenerator: null,
            schemaRepository: null);

        var filter = Subject(options => options.TagActionsBy(_ => ["SharedGroup"]));
        filter.Apply(document, filterContext);

        Assert.Empty(document.Tags);
    }

    [Fact]
    public void Apply_WhenMultipleAnnotatedControllersShareTag_FirstControllerMetadataWins()
    {
        var document = new OpenApiDocument();
        var firstControllerAction = ApiDescriptionFactory.Create<FakeControllerWithSwaggerAnnotations>(
            c => nameof(c.ActionWithNoAttributes));
        var secondControllerAction = ApiDescriptionFactory.Create<SecondAnnotatedController>(
            c => nameof(c.Get));

        var filterContext = new DocumentFilterContext(
            apiDescriptions: [firstControllerAction, secondControllerAction],
            schemaGenerator: null,
            schemaRepository: null);

        var filter = Subject(options => options.TagActionsBy(_ => ["SharedGroup"]));
        filter.Apply(document, filterContext);

        var tag = Assert.Single(document.Tags);
        Assert.Equal("SharedGroup", tag.Name);
        Assert.Equal("Description for FakeControllerWithSwaggerAnnotations", tag.Description);
        Assert.Equal("http://tempuri.org/", tag.ExternalDocs.Url.ToString());
    }

    [Fact]
    public void Apply_FallsBackToControllerName_WhenTagsSelectorIsNull()
    {
        var document = new OpenApiDocument();
        var apiDescription = ApiDescriptionFactory.Create<DescriptionOnlyTaggedController>(c => nameof(c.Get));
        var filterContext = new DocumentFilterContext(
            apiDescriptions: [apiDescription],
            schemaGenerator: null,
            schemaRepository: null);

        var filter = Subject(options => options.TagActionsBy(null));
        filter.Apply(document, filterContext);

        var tag = Assert.Single(document.Tags);
        Assert.Equal(nameof(DescriptionOnlyTaggedController), tag.Name);
        Assert.Equal("Catalog items operations", tag.Description);
    }

    [Fact]
    public void GetSwagger_WithEnableAnnotations_AppliesSwaggerTagToDefaultControllerTag()
    {
        var annotatedAction = CreateApiDescriptionWithEndpointMetadata<CatalogItemsController>(
            c => nameof(c.Get),
            relativePath: "catalog-items");

        var document = GenerateDocument(
            [annotatedAction],
            options => options.EnableAnnotations());

        var tag = Assert.Single(document.Tags);
        Assert.Equal("CatalogItems", tag.Name);
        Assert.Equal("Catalog items management", tag.Description);
        Assert.Equal("https://docs.example.com/catalog", tag.ExternalDocs.Url.ToString());

        var operation = document.Paths["/catalog-items"].Operations[HttpMethod.Get];
        var operationTag = Assert.Single(operation.Tags);
        Assert.Equal("CatalogItems", operationTag.Name);
    }

    [Fact]
    public void GetSwagger_WithEnableAnnotationsAndControllerTagsAttribute_AppliesSwaggerTagToTagsMetadataWithoutControllerTag()
    {
        var annotatedAction = CreateApiDescriptionWithEndpointMetadata<ControllerWithTagsAndSwaggerTag>(
            c => nameof(c.Get),
            relativePath: "tagged-items");

        var document = GenerateDocument(
            [annotatedAction],
            options => options.EnableAnnotations());

        var tag = Assert.Single(document.Tags);
        Assert.Equal("Catalog", tag.Name);
        Assert.Equal("Tagged catalog description", tag.Description);

        var operation = document.Paths["/tagged-items"].Operations[HttpMethod.Get];
        var operationTag = Assert.Single(operation.Tags);
        Assert.Equal("Catalog", operationTag.Name);
    }

    [Fact]
    public void GetSwagger_WithEnableAnnotationsAndActionTagsAttribute_AppliesSwaggerTagToControllerAndActionTags()
    {
        var defaultAction = CreateApiDescriptionWithEndpointMetadata<OrdersWithActionTagController>(
            c => nameof(c.ListOrders),
            relativePath: "orders");
        var adminAction = CreateApiDescriptionWithEndpointMetadata<OrdersWithActionTagController>(
            c => nameof(c.PurgeOrders),
            relativePath: "orders/purge");

        var document = GenerateDocument(
            [defaultAction, adminAction],
            options => options.EnableAnnotations());

        Assert.Equal(2, document.Tags.Count);

        var ordersTag = Assert.Single(document.Tags, t => t.Name == "OrdersWithActionTag");
        Assert.Equal("Orders operations", ordersTag.Description);

        var adminTag = Assert.Single(document.Tags, t => t.Name == "Admin");
        Assert.Equal("Orders operations", adminTag.Description);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GetSwagger_WithEnableAnnotationsAndTagActionsBy_AppliesSwaggerTagToSelectedTagWithoutDuplicateControllerTag(
        bool enableAnnotationsFirst)
    {
        var annotatedAction = CreateApiDescriptionWithEndpointMetadata<DescriptionOnlyTaggedController>(
            c => nameof(c.Get),
            relativePath: "items");

        var document = GenerateDocument(
            [annotatedAction],
            options =>
            {
                if (enableAnnotationsFirst)
                {
                    options.EnableAnnotations();
                    options.TagActionsBy(_ => ["Catalog"]);
                }
                else
                {
                    options.TagActionsBy(_ => ["Catalog"]);
                    options.EnableAnnotations();
                }
            });

        var tag = Assert.Single(document.Tags);
        Assert.Equal("Catalog", tag.Name);
        Assert.Equal("Catalog items operations", tag.Description);
        Assert.Null(tag.ExternalDocs);

        var operation = document.Paths["/items"].Operations[HttpMethod.Get];
        var operationTag = Assert.Single(operation.Tags);
        Assert.Equal("Catalog", operationTag.Name);
    }

    [Fact]
    public void CreateInstance_SucceedsWhenServiceProviderDoesNotExposeIServiceProviderIsService()
    {
        using var innerProvider = new ServiceCollection().BuildServiceProvider();
        var wrappedProvider = new ServiceProviderWithoutIsService(innerProvider);

        var filter = ActivatorUtilities.CreateInstance<AnnotationsDocumentFilter>(wrappedProvider);

        Assert.NotNull(filter);
    }

    private static AnnotationsDocumentFilter Subject()
        => new();

    private static AnnotationsDocumentFilter Subject(Action<SwaggerGenOptions> configure)
    {
        var options = new SwaggerGenOptions();
        options.EnableAnnotations();
        configure(options);

        var descriptor = Assert.Single(
            options.DocumentFilterDescriptors,
            d => d.Type == typeof(AnnotationsDocumentFilter));

        return Assert.IsType<AnnotationsDocumentFilter>(descriptor.FilterInstance);
    }

    private static OpenApiDocument GenerateDocument(
        IReadOnlyList<ApiDescription> apiDescriptions,
        Action<SwaggerGenOptions> configure)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IWebHostEnvironment>(new FakeWebHostEnvironment());
        services.AddSingleton<IApiDescriptionGroupCollectionProvider>(
            new FakeApiDescriptionGroupCollectionProvider(apiDescriptions));

        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo { Title = "Test API", Version = "v1" });
            configure(options);
        });

        using var serviceProvider = services.BuildServiceProvider();
        var swaggerProvider = serviceProvider.GetRequiredService<ISwaggerProvider>();

        return swaggerProvider.GetSwagger("v1");
    }

    private static ApiDescription CreateApiDescriptionWithEndpointMetadata<TController>(
        Func<TController, string> actionNameSelector,
        string relativePath)
        where TController : new()
    {
        var apiDescription = ApiDescriptionFactory.Create(
            actionNameSelector,
            groupName: "v1",
            httpMethod: "GET",
            relativePath: relativePath);

        var actionDescriptor = (ControllerActionDescriptor)apiDescription.ActionDescriptor;
        actionDescriptor.EndpointMetadata =
        [
            .. actionDescriptor.ControllerTypeInfo.GetCustomAttributes(inherit: true),
            .. actionDescriptor.MethodInfo.GetCustomAttributes(inherit: true),
        ];

        return apiDescription;
    }

    [SwaggerTag("Catalog items operations")]
    private sealed class DescriptionOnlyTaggedController
    {
        public void Get()
        {
        }
    }

    [SwaggerTag("Second controller description", "https://second.example.com/")]
    private sealed class SecondAnnotatedController
    {
        public void Get()
        {
        }
    }

    [SwaggerTag("Catalog items management", "https://docs.example.com/catalog")]
    private sealed class CatalogItemsController
    {
        public void Get()
        {
        }
    }

    [Tags("Catalog")]
    [SwaggerTag("Tagged catalog description")]
    private sealed class ControllerWithTagsAndSwaggerTag
    {
        public void Get()
        {
        }
    }

    [SwaggerTag("Orders operations")]
    private sealed class OrdersWithActionTagController
    {
        public void ListOrders()
        {
        }

        [Tags("Admin")]
        public void PurgeOrders()
        {
        }
    }

    private sealed class UnannotatedController
    {
        public void Get()
        {
        }
    }

    private sealed class ServiceProviderWithoutIsService(IServiceProvider inner) : IServiceProvider
    {
        public object GetService(Type serviceType)
            => serviceType == typeof(IServiceProviderIsService) ? null : inner.GetService(serviceType);
    }

    private sealed class FakeApiDescriptionGroupCollectionProvider(IReadOnlyList<ApiDescription> items)
        : IApiDescriptionGroupCollectionProvider
    {
        public ApiDescriptionGroupCollection ApiDescriptionGroups { get; } =
            new([new ApiDescriptionGroup("v1", items)], version: 1);
    }

    private sealed class FakeWebHostEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "TestApp";

        public IFileProvider ContentRootFileProvider { get; set; }

        public string ContentRootPath { get; set; } = string.Empty;

        public string EnvironmentName { get; set; } = "Production";

        public string WebRootPath { get; set; } = string.Empty;

        public IFileProvider WebRootFileProvider { get; set; }
    }
}
