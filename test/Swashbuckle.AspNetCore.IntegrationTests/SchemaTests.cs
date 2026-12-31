using System.Net.Http.Headers;
using NJsonSchema;
using NJsonSchema.References;

namespace Swashbuckle.AspNetCore.IntegrationTests;

public class SchemaTests
{
    [Theory]
    [MemberData(nameof(SnapshotTestData.Snapshots), MemberType = typeof(SnapshotTestData))]
    public async Task OpenApiDocumentsAreValid(string snapshot, Version version)
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;

        var schemaPath = Path.Combine(SnapshotTestData.SchemasPath(), $"schema.{version.Major}.{version.Minor}.json");
        var snapshotPath = Path.Combine(SnapshotTestData.SnapshotsPath(), snapshot);

        var schema = await JsonSchema.FromFileAsync(schemaPath, UserAgentReferenceResolver.Create, cancellationToken);
        var specification = await File.ReadAllTextAsync(snapshotPath, cancellationToken);

        // Act
        var actual = schema.Validate(specification);

        // Assert
        Assert.NotNull(actual);
        Assert.Empty(actual);
    }

    /// <summary>
    /// Resolves external schema references using an HTTP client that sends a <c>User-Agent</c> header,
    /// as json-schema.org may reject requests that do not specify one with an HTTP 403 response.
    /// </summary>
    private sealed class UserAgentReferenceResolver(JsonSchemaAppender appender) : JsonReferenceResolver(appender)
    {
        private static readonly HttpClient HttpClient = CreateHttpClient();

        public static JsonReferenceResolver Create(JsonSchema schema)
            => new UserAgentReferenceResolver(new JsonSchemaAppender(schema, new DefaultTypeNameGenerator()));

        public override async Task<IJsonReference> ResolveUrlReferenceAsync(string url, CancellationToken cancellationToken = default)
        {
            var json = await HttpClient.GetStringAsync(url, cancellationToken);
            return await JsonSchema.FromJsonAsync(json, url, cancellationToken);
        }

        private static HttpClient CreateHttpClient()
        {
            var assemblyName = typeof(SchemaTests).Assembly.GetName();

            var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue(assemblyName.Name!, assemblyName.Version!.ToString()));

            return client;
        }
    }
}
