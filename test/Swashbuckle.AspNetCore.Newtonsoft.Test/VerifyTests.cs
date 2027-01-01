using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.OpenApi;
using Newtonsoft.Json;
using Swashbuckle.AspNetCore.SwaggerGen;
using Swashbuckle.AspNetCore.SwaggerGen.Test;
using Swashbuckle.AspNetCore.TestSupport;

namespace Swashbuckle.AspNetCore.Newtonsoft.Test;

public class VerifyTests
{
    [Fact]
    public async Task GenerateSchema_UseAllOfForInheritance_WithNonPublicJsonProperties()
    {
        var generatorOptions = new SchemaGeneratorOptions { UseAllOfForInheritance = true };
        var subject = new SchemaGenerator(
            generatorOptions,
            new NewtonsoftDataContractResolver(new JsonSerializerSettings()));
        var schemaRepository = new SchemaRepository();

        subject.GenerateSchema(typeof(NonPublicJsonPropertyType), schemaRepository);

        var document = new OpenApiDocument
        {
            Components = new OpenApiComponents
            {
                Schemas = schemaRepository.Schemas
            }
        };

        using var stringWriter = new StringWriter();
        document.SerializeAs(OpenApiSpecVersion.OpenApi3_0, new OpenApiJsonWriter(stringWriter));

        await Verifier.Verify(stringWriter.ToString())
                      .UseDirectory($"snapshots/{Environment.Version.Major}_{Environment.Version.Minor}");
    }

    [Theory]
    [InlineData(nameof(FakeControllerWithAsyncEnumerable.ReturnsAsyncEnumerable))]
    [InlineData(nameof(FakeControllerWithAsyncEnumerable.ReturnsTypeImplementingAsyncEnumerable))]
    public async Task GetSwagger_ActionReturnsAsyncEnumerable(string action)
    {
        var apiDescription = ApiDescriptionFactory.Create<FakeControllerWithAsyncEnumerable>(
            _ => action,
            groupName: "v1",
            httpMethod: "GET",
            relativePath: "resource",
            supportedResponseTypes:
            [
                new ApiResponseType
                {
                    ApiResponseFormats = [new ApiResponseFormat { MediaType = "application/json" }],
                    StatusCode = 200,
                },
            ]);

        var subject = new SwaggerGenerator(
            new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                }
            },
            new FakeApiDescriptionGroupCollectionProvider([apiDescription]),
            new SchemaGenerator(new SchemaGeneratorOptions(), new NewtonsoftDataContractResolver(new JsonSerializerSettings())));

        var document = subject.GetSwagger("v1");

        using var stringWriter = new StringWriter();
        document.SerializeAs(OpenApiSpecVersion.OpenApi3_0, new OpenApiJsonWriter(stringWriter));

        await Verifier.Verify(stringWriter.ToString())
                      .UseDirectory($"snapshots/{Environment.Version.Major}_{Environment.Version.Minor}")
                      .UseParameters(action);
    }
}
