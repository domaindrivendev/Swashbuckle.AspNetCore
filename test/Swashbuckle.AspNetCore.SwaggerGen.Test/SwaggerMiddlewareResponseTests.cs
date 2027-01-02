using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using NSubstitute;
using Swashbuckle.AspNetCore.Swagger;

namespace Swashbuckle.AspNetCore.SwaggerGen.Test;

public static class SwaggerMiddlewareResponseTests
{
    [Theory]
    [InlineData("json")]
    [InlineData("yaml")]
    public static async Task Response_Contains_The_Whole_Document(string extension)
    {
        var document = CreateDocument(string.Concat(Enumerable.Repeat("a\u00e9\u20ac\ud83d\ude00", 20_000)));

        var actual = await GetResponseAsync(HttpMethods.Get, extension, document);

        Assert.Equal(200, actual.StatusCode);
        Assert.Equal(Serialize(document, extension), ((MemoryStream)actual.Body).ToArray());
    }

    [Theory]
    [InlineData("json")]
    [InlineData("yaml")]
    public static async Task Response_To_Head_Request_Has_Length_Of_The_Document(string extension)
    {
        var document = CreateDocument(new string('\u20ac', 50_000));

        var actual = await GetResponseAsync(HttpMethods.Head, extension, document);

        Assert.Equal(200, actual.StatusCode);
        Assert.Equal(0, actual.Body.Length);
        Assert.Equal(Serialize(document, extension).Length, actual.ContentLength);
    }

    [Theory]
    [InlineData("json")]
    [InlineData("yaml")]
    public static async Task Response_Does_Not_Depend_On_The_Current_Culture(string extension)
    {
        var document = CreateDocument("Description");
        document.Extensions = new Dictionary<string, IOpenApiExtension>() { ["x-number"] = new DecimalExtension() };

        var originalCulture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");

            var actual = await GetResponseAsync(HttpMethods.Get, extension, document);

            Assert.Contains("1.5", Encoding.UTF8.GetString(((MemoryStream)actual.Body).ToArray()));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public static async Task Response_Replaces_Invalid_Characters()
    {
        var actual = await GetResponseAsync(HttpMethods.Get, "json", CreateDocument("before\ud800after"));

        Assert.Contains("before\ufffdafter", Encoding.UTF8.GetString(((MemoryStream)actual.Body).ToArray()));
    }

    [Fact]
    public static async Task Response_Is_Not_Started_If_Serialization_Fails()
    {
        var document = CreateDocument(new string('a', 100_000));
        document.Extensions = new Dictionary<string, IOpenApiExtension>() { ["x-error"] = new ThrowingExtension() };

        var context = CreateContext(HttpMethods.Get, "json");

        await Assert.ThrowsAsync<NotSupportedException>(() => CreatePipeline(document)(context));

        Assert.False(context.Response.HasStarted);
        Assert.Equal(0, context.Response.Body.Length);
        Assert.Null(context.Response.ContentType);
    }

    private static OpenApiDocument CreateDocument(string description) => new()
    {
        Info = new OpenApiInfo() { Title = "Test API", Version = "v1", Description = description },
        Paths = [],
    };

    private static byte[] Serialize(OpenApiDocument document, string extension)
    {
        using var textWriter = new StringWriter(CultureInfo.InvariantCulture);

        document.SerializeAs(
            OpenApiSpecVersion.OpenApi3_0,
            extension is "json" ? new OpenApiJsonWriter(textWriter) : new OpenApiYamlWriter(textWriter));

        return Encoding.UTF8.GetBytes(textWriter.ToString());
    }

    private static async Task<HttpResponse> GetResponseAsync(string method, string extension, OpenApiDocument document)
    {
        var context = CreateContext(method, extension);

        await CreatePipeline(document)(context);

        return context.Response;
    }

    private static DefaultHttpContext CreateContext(string method, string extension)
    {
        var context = new DefaultHttpContext();

        context.Request.Method = method;
        context.Request.Path = $"/swagger/v1/swagger.{extension}";
        context.Response.Body = new MemoryStream();

        return context;
    }

    private static RequestDelegate CreatePipeline(OpenApiDocument document)
    {
        var swaggerProvider = Substitute.For<ISwaggerProvider>();
        swaggerProvider
            .GetSwagger("v1", Arg.Any<string>(), Arg.Any<string>())
            .Returns(document);

        var services = new ServiceCollection()
            .AddRoutingCore()
            .AddSingleton(swaggerProvider)
            .BuildServiceProvider();

        var app = new ApplicationBuilder(services);
        app.UseSwagger(new SwaggerOptions());

        var pipeline = app.Build();

        return async (context) =>
        {
            context.RequestServices = services;
            await pipeline(context);
        };
    }

    private sealed class DecimalExtension : IOpenApiExtension
    {
        public void Write(IOpenApiWriter writer, OpenApiSpecVersion specVersion) => writer.WriteValue(1.5m);
    }

    private sealed class ThrowingExtension : IOpenApiExtension
    {
        public void Write(IOpenApiWriter writer, OpenApiSpecVersion specVersion) => throw new NotSupportedException();
    }
}
