using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Swashbuckle.AspNetCore.SwaggerGen.Test.Fixtures;
using Swashbuckle.AspNetCore.TestSupport;

namespace Swashbuckle.AspNetCore.SwaggerGen.Test.ApiDescriptionExtensions;

public class ApiDescriptionExtensionsTests
{
    [Fact]
    public void TryGetMethodInfo_GetsMethodInfo_IfControllerActionDescriptor()
    {
        var apiDescription = ApiDescriptionFactory.Create<FakeController>(c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: "POST", relativePath: "/");

        var result = apiDescription.TryGetMethodInfo(out var methodInfo);

        Assert.True(result);
        Assert.NotNull(methodInfo);
    }

    [Fact]
    public void TryGetMethodInfo_GetsMethodInfo_IfEndpointActionDescriptor()
    {
        var testMethodInfo = typeof(TestMinimalApiMethod).GetMethod("RequestDelegate");

        var actionDescriptor = new ActionDescriptor();
        actionDescriptor.EndpointMetadata = [testMethodInfo];
        actionDescriptor.Parameters = testMethodInfo
            .GetParameters()
            .Select(p => new ParameterDescriptor
            {
                Name = p.Name,
                ParameterType = p.ParameterType
            })
            .ToList();

        var apiDescription = ApiDescriptionFactory.Create(actionDescriptor, testMethodInfo, groupName: "v1", httpMethod: "POST", relativePath: "/");

        var result = apiDescription.TryGetMethodInfo(out var methodInfo);

        Assert.True(result);
        Assert.NotNull(methodInfo);
    }

    [Theory]
    [InlineData(typeof(BaseController), nameof(BaseController.Action), true, new[] { "action/base", "controller/base" })]
    [InlineData(typeof(BaseController), nameof(BaseController.PlainAction), false, new[] { "controller/base" })]
    [InlineData(typeof(OverridingController), nameof(OverridingController.Action), false, new[] { "action/base", "controller/base" })]
#pragma warning disable CS0618 // Type or member is obsolete
    [InlineData(typeof(ObsoleteController), nameof(ObsoleteController.PlainAction), true, new[] { "controller/obsolete" })]
#pragma warning restore CS0618
    public void CustomAttributes_OfType_MatchesAllCustomAttributes(
        Type controllerType,
        string actionName,
        bool isObsolete,
        string[] contentTypes)
    {
        var apiDescription = ApiDescriptionFactory.Create(controllerType.GetMethod(actionName));

        // ObsoleteAttribute is not inherited, whereas ProducesAttribute is
        Assert.Equal(isObsolete, apiDescription.HasCustomAttribute<ObsoleteAttribute>());
        Assert.Equal(contentTypes, apiDescription.CustomAttributes<ProducesAttribute>().SelectMany((p) => p.ContentTypes));

        Assert.Equal(
            apiDescription.CustomAttributes().OfType<ObsoleteAttribute>().Any(),
            apiDescription.HasCustomAttribute<ObsoleteAttribute>());

        Assert.Equal(
            apiDescription.CustomAttributes().OfType<ProducesAttribute>().SelectMany((p) => p.ContentTypes),
            apiDescription.CustomAttributes<ProducesAttribute>().SelectMany((p) => p.ContentTypes));
    }

    [Fact]
    public void CustomAttributes_OfType_ReturnsNothing_IfNoMethodInfo()
    {
        var apiDescription = ApiDescriptionFactory.Create(new ActionDescriptor(), null);

        Assert.False(apiDescription.HasCustomAttribute<ObsoleteAttribute>());
        Assert.Empty(apiDescription.CustomAttributes<ProducesAttribute>());
    }

    [Produces("controller/base")]
    public class BaseController
    {
        [Obsolete("For testing")]
        [Produces("action/base")]
        public virtual void Action()
        {
        }

        public virtual void PlainAction()
        {
        }
    }

    public class OverridingController : BaseController
    {
#pragma warning disable CS0672 // Member overrides obsolete member
        public override void Action()
#pragma warning restore CS0672
        {
        }
    }

    [Obsolete("For testing")]
    [Produces("controller/obsolete")]
    public class ObsoleteController
    {
        public void PlainAction()
        {
        }
    }
}
