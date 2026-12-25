using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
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

        var tag = document.Tags.Single(t => t.Name == "FakeControllerWithSwaggerAnnotations");
        Assert.Equal("Description for FakeControllerWithSwaggerAnnotations", tag.Description);
        Assert.Equal("http://tempuri.org/", tag.ExternalDocs.Url.ToString());
    }

    [Fact]
    public void Apply_UsesCustomTagActionsBySelector_AndSkipsEmptyOrUnannotatedDescriptions()
    {
        var options = new SwaggerGenOptions();
        options.TagActionsBy(_ => [null, string.Empty, "CustomGroup", "SecondaryGroup"]);

        var document = new OpenApiDocument
        {
            Tags = new HashSet<OpenApiTag>
            {
                new() { Name = "CustomGroup" },
                new()
                {
                    Name = "SecondaryGroup",
                    Description = "Existing description",
                    ExternalDocs = new OpenApiExternalDocs { Url = new("https://existing.example.com/") },
                },
            },
        };

        var annotatedControllerAction = ApiDescriptionFactory.Create<FakeControllerWithSwaggerAnnotations>(
            c => nameof(c.ActionWithNoAttributes));
        var descriptionOnlyControllerAction = ApiDescriptionFactory.Create<DescriptionOnlyTaggedController>(
            c => nameof(c.Get));
        var unannotatedControllerAction = ApiDescriptionFactory.Create<UnannotatedController>(
            c => nameof(c.Get));
        var nonControllerEndpoint = new ApiDescription
        {
            ActionDescriptor = new ActionDescriptor(),
            HttpMethod = "GET",
            RelativePath = "minimal",
        };

        var filterContext = new DocumentFilterContext(
            apiDescriptions:
            [
                annotatedControllerAction,
                descriptionOnlyControllerAction,
                unannotatedControllerAction,
                nonControllerEndpoint,
            ],
            schemaGenerator: null,
            schemaRepository: null);

        var filter = new AnnotationsDocumentFilter(Options.Create(options));
        filter.Apply(document, filterContext);

        Assert.DoesNotContain(document.Tags, t => t.Name == nameof(FakeControllerWithSwaggerAnnotations));
        Assert.DoesNotContain(document.Tags, t => t.Name == nameof(DescriptionOnlyTaggedController));
        Assert.DoesNotContain(document.Tags, t => t.Name == nameof(UnannotatedController));
        Assert.Equal(2, document.Tags.Count);

        var customGroup = Assert.Single(document.Tags, t => t.Name == "CustomGroup");
        Assert.Equal("Description for FakeControllerWithSwaggerAnnotations", customGroup.Description);
        Assert.Equal("http://tempuri.org/", customGroup.ExternalDocs.Url.ToString());

        var secondaryGroup = Assert.Single(document.Tags, t => t.Name == "SecondaryGroup");
        Assert.Equal("Existing description", secondaryGroup.Description);
        Assert.Equal("https://existing.example.com/", secondaryGroup.ExternalDocs.Url.ToString());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GetSwagger_WithEnableAnnotationsAndTagActionsBy_AppliesSwaggerTagToSelectedTagWithoutDuplicateControllerTag(
        bool enableAnnotationsFirst)
    {
        var annotatedAction = ApiDescriptionFactory.Create<DescriptionOnlyTaggedController>(
            c => nameof(c.Get),
            groupName: "v1",
            httpMethod: "GET",
            relativePath: "items");

        var services = new ServiceCollection();
        services.AddSingleton<IWebHostEnvironment>(new FakeWebHostEnvironment());
        services.AddSingleton<IApiDescriptionGroupCollectionProvider>(
            new FakeApiDescriptionGroupCollectionProvider([annotatedAction]));

        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo { Title = "Test API", Version = "v1" });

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

        using var serviceProvider = services.BuildServiceProvider();
        var swaggerProvider = serviceProvider.GetRequiredService<ISwaggerProvider>();

        var document = swaggerProvider.GetSwagger("v1");

        var tag = Assert.Single(document.Tags);
        Assert.Equal("Catalog", tag.Name);
        Assert.Equal("Catalog items operations", tag.Description);
        Assert.Null(tag.ExternalDocs);

        var operation = document.Paths["/items"].Operations[HttpMethod.Get];
        var operationTag = Assert.Single(operation.Tags);
        Assert.Equal("Catalog", operationTag.Name);
    }

    [Fact]
    public void Constructor_ThrowsArgumentNullException_WhenOptionsAccessorIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new AnnotationsDocumentFilter(swaggerGenOptionsAccessor: null));
    }

    private static AnnotationsDocumentFilter Subject()
        => new();

    [SwaggerTag("Catalog items operations")]
    private sealed class DescriptionOnlyTaggedController
    {
        public void Get()
        {
        }
    }

    private sealed class UnannotatedController
    {
        public void Get()
        {
        }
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
