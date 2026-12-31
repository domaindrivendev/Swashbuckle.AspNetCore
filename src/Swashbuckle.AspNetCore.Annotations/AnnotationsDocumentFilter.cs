using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Swashbuckle.AspNetCore.Annotations;

public class AnnotationsDocumentFilter : IDocumentFilter
{
    private readonly SwaggerGeneratorOptions _swaggerGeneratorOptions;

    public AnnotationsDocumentFilter()
    {
    }

    internal AnnotationsDocumentFilter(SwaggerGeneratorOptions swaggerGeneratorOptions)
    {
        _swaggerGeneratorOptions = swaggerGeneratorOptions;
    }

    public void Apply(OpenApiDocument swaggerDoc, DocumentFilterContext context)
    {
        swaggerDoc.Tags ??= new SortedSet<OpenApiTag>(OpenApiTagComparer.Instance);

        var controllers = context.ApiDescriptions
            .Where(apiDesc => apiDesc.ActionDescriptor is ControllerActionDescriptor)
            .GroupBy(apiDesc => ((ControllerActionDescriptor)apiDesc.ActionDescriptor).ControllerTypeInfo);

        foreach (var controllerGroup in controllers)
        {
            var swaggerTagAttribute = controllerGroup.Key
                .GetCustomAttributes(true)
                .OfType<SwaggerTagAttribute>()
                .FirstOrDefault();

            if (swaggerTagAttribute is null)
            {
                continue;
            }

            var tagNames = controllerGroup
                .SelectMany(GetTagNames)
                .Where(tagName => !string.IsNullOrEmpty(tagName))
                .Distinct(StringComparer.Ordinal);

            foreach (var tagName in tagNames)
            {
                ApplySwaggerTagAttribute(swaggerDoc, tagName, swaggerTagAttribute);
            }
        }
    }

    private IList<string> GetTagNames(ApiDescription apiDescription)
    {
        if (_swaggerGeneratorOptions?.TagsSelector is { } tagsSelector)
        {
            return tagsSelector(apiDescription);
        }

        var actionDescriptor = (ControllerActionDescriptor)apiDescription.ActionDescriptor;
        return [actionDescriptor.ControllerName];
    }

    private static void ApplySwaggerTagAttribute(
        OpenApiDocument document,
        string tagName,
        SwaggerTagAttribute swaggerTagAttribute)
    {
        var tag = document.Tags.FirstOrDefault((p) => p?.Name == tagName);

        if (tag is null)
        {
            tag = new() { Name = tagName };
            document.Tags.Add(tag);
        }

        tag.Description ??= swaggerTagAttribute.Description;

        if (swaggerTagAttribute.ExternalDocsUrl is { } url)
        {
            tag.ExternalDocs ??= new OpenApiExternalDocs { Url = new(url) };
        }
    }
}
