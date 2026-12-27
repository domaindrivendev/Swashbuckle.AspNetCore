using System.Xml.XPath;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.OpenApi;

namespace Swashbuckle.AspNetCore.SwaggerGen;

public class XmlCommentsDocumentFilter(IReadOnlyDictionary<string, XPathNavigator> xmlDocMembers, SwaggerGeneratorOptions options) : IDocumentFilter
{
    private const string SummaryTag = "summary";

    private readonly IReadOnlyDictionary<string, XPathNavigator> _xmlDocMembers = xmlDocMembers;
    private readonly SwaggerGeneratorOptions _options = options;

    public void Apply(OpenApiDocument swaggerDoc, DocumentFilterContext context)
    {
        // Collect (unique) pairs of tag names and controller types, as multiple controllers can share the same tag
        var controllerNamesAndTypes = context.ApiDescriptions
            .Select(apiDesc => new { ApiDesc = apiDesc, ActionDesc = apiDesc.ActionDescriptor as ControllerActionDescriptor })
            .Where(x => x.ActionDesc != null)
            .Select(x => new KeyValuePair<string, Type>(
                _options?.TagsSelector(x.ApiDesc).FirstOrDefault() ?? x.ActionDesc.ControllerName,
                x.ActionDesc.ControllerTypeInfo.AsType()))
            .Distinct();

        foreach (var nameAndType in controllerNamesAndTypes)
        {
            var memberName = XmlCommentsNodeNameHelper.GetMemberNameForType(nameAndType.Value);

            if (!_xmlDocMembers.TryGetValue(memberName, out var typeNode))
            {
                continue;
            }

            var summaryNode = typeNode.SelectFirstChild(SummaryTag);
            if (summaryNode != null)
            {
                swaggerDoc.Tags ??= new HashSet<OpenApiTag>();

                var name = nameAndType.Key;
                var tag = swaggerDoc.Tags.FirstOrDefault((p) => p?.Name == name);

                if (tag is null)
                {
                    tag = new() { Name = name };
                    swaggerDoc.Tags.Add(tag);
                }

                tag.Description ??= XmlCommentsTextHelper.Humanize(summaryNode.InnerXml, _options?.XmlCommentEndOfLine);
            }
        }
    }
}
