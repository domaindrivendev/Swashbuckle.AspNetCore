using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using NSubstitute;
using Swashbuckle.AspNetCore.Swagger;

namespace Swashbuckle.AspNetCore.SwaggerGen.Test;

public static class SwaggerMiddlewareRouteTemplateTests
{
    [Fact]
    public static void UseSwagger_Works_With_AddRoutingCore()
    {
        var (pipeline, _) = CreatePipeline();
        Assert.NotNull(pipeline);
    }

    [Theory]
    [InlineData("/swagger/v1/swagger.json", 200, "application/json;charset=utf-8")]
    [InlineData("/swagger/v1/swagger.yaml", 200, "text/yaml;charset=utf-8")]
    [InlineData("/swagger/v1/swagger.yml", 200, "text/yaml;charset=utf-8")]
    [InlineData("/swagger/v1/swagger.JSON", 200, "application/json;charset=utf-8")]
    [InlineData("/swagger/v1/swagger.YAML", 200, "application/json;charset=utf-8")]
    [InlineData("/swagger/v1/swagger.txt", 404, null)]
    [InlineData("/swagger/v1/swagger.html", 404, null)]
    [InlineData("/swagger/v1/swagger.jsonx", 404, null)]
    public static async Task UseSwagger_Default_Route_Template_Only_Matches_Supported_Extensions(
        string path,
        int expectedStatusCode,
        string expectedContentType)
    {
        var (pipeline, services) = CreatePipeline();

        using var scope = services.CreateScope();

        var context = new DefaultHttpContext()
        {
            RequestServices = scope.ServiceProvider,
        };

        context.Request.Method = HttpMethods.Get;
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();

        await pipeline(context);

        Assert.Equal(expectedStatusCode, context.Response.StatusCode);
        Assert.Equal(expectedContentType, context.Response.ContentType);
    }

    [Theory]
    [InlineData("GET", "/", 0)]
    [InlineData("GET", "/api/products", 0)]
    [InlineData("POST", "/swagger/v1/swagger.json", 0)]
    [InlineData("GET", "/swagger/v1/swagger.json", 1)]
    public static async Task UseSwagger_Only_Resolves_The_Swagger_Provider_For_Document_Requests(
        string method,
        string path,
        int expectedCount)
    {
        var count = 0;
        var swaggerProvider = Substitute.For<ISwaggerProvider>();
        swaggerProvider
            .GetSwagger("v1", Arg.Any<string>(), Arg.Any<string>())
            .Returns(new OpenApiDocument()
            {
                Info = new OpenApiInfo() { Title = "Test API", Version = "v1" },
            });

        using var services = new ServiceCollection()
            .AddRoutingCore()
            .AddTransient((_) =>
            {
                count++;
                return swaggerProvider;
            })
            .BuildServiceProvider();

        var app = new ApplicationBuilder(services);
        app.UseSwagger(new SwaggerOptions());
        var pipeline = app.Build();

        using var scope = services.CreateScope();

        var context = new DefaultHttpContext()
        {
            RequestServices = scope.ServiceProvider,
        };

        context.Request.Method = method;
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();

        await pipeline(context);

        Assert.Equal(expectedCount, count);
        Assert.Equal(expectedCount is 0 ? 404 : 200, context.Response.StatusCode);
    }

    [Fact]
    public static async Task UseSwagger_Does_Not_Resolve_The_Swagger_Provider_If_There_Is_An_Async_Provider()
    {
        var count = 0;
        var asyncSwaggerProvider = Substitute.For<IAsyncSwaggerProvider>();
        asyncSwaggerProvider
            .GetSwaggerAsync("v1", Arg.Any<string>(), Arg.Any<string>())
            .Returns(new OpenApiDocument()
            {
                Info = new OpenApiInfo() { Title = "Async API", Version = "v1" },
            });

        using var services = new ServiceCollection()
            .AddRoutingCore()
            .AddSingleton(asyncSwaggerProvider)
            .AddTransient((_) =>
            {
                count++;
                return Substitute.For<ISwaggerProvider>();
            })
            .BuildServiceProvider();

        var app = new ApplicationBuilder(services);
        app.UseSwagger(new SwaggerOptions());
        var pipeline = app.Build();

        using var scope = services.CreateScope();
        using var body = new MemoryStream();

        var context = new DefaultHttpContext()
        {
            RequestServices = scope.ServiceProvider,
        };

        context.Request.Method = HttpMethods.Get;
        context.Request.Path = "/swagger/v1/swagger.json";
        context.Response.Body = body;

        await pipeline(context);

        Assert.Equal(200, context.Response.StatusCode);
        Assert.Contains("Async API", Encoding.UTF8.GetString(body.ToArray()));
        Assert.Equal(0, count);
    }

    private static (RequestDelegate Pipeline, IServiceProvider Services) CreatePipeline()
    {
        var swaggerProvider = Substitute.For<ISwaggerProvider>();
        swaggerProvider
            .GetSwagger("v1", Arg.Any<string>(), Arg.Any<string>())
            .Returns(new OpenApiDocument()
            {
                Info = new OpenApiInfo() { Title = "Test API", Version = "v1" },
            });
        var services = new ServiceCollection()
            .AddRoutingCore()
            .AddSingleton(swaggerProvider)
            .BuildServiceProvider();

        var app = new ApplicationBuilder(services);
        app.UseSwagger(new SwaggerOptions());

        return (app.Build(), services);
    }
}

