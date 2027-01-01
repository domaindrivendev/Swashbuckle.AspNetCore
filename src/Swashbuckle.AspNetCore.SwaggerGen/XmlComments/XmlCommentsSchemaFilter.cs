using System.Reflection;
using System.Xml.XPath;
using Microsoft.OpenApi;

namespace Swashbuckle.AspNetCore.SwaggerGen;

public class XmlCommentsSchemaFilter(IReadOnlyDictionary<string, XPathNavigator> xmlDocMembers, SwaggerGeneratorOptions options) : ISchemaFilter
{
    private readonly IReadOnlyDictionary<string, XPathNavigator> _xmlDocMembers = xmlDocMembers;
    private readonly SwaggerGeneratorOptions _options = options;

    public void Apply(IOpenApiSchema schema, SchemaFilterContext context)
    {
        ApplyTypeTags(schema, context);

        if (context.MemberInfo != null)
        {
            ApplyMemberTags(schema, context);
        }

        ApplyEnumMemberTags(schema, context);
    }

    private void ApplyEnumMemberTags(IOpenApiSchema schema, SchemaFilterContext context)
    {
        if (schema is not OpenApiSchema { OneOf: { Count: > 0 } oneOf })
        {
            return;
        }

        var enumType = Nullable.GetUnderlyingType(context.Type) ?? context.Type;

        if (!enumType.IsEnum)
        {
            return;
        }

        foreach (var memberSchema in oneOf.OfType<OpenApiSchema>())
        {
            if (memberSchema.Title is not { Length: > 0 } memberName ||
                enumType.GetField(memberName) is not { } field)
            {
                continue;
            }

            // Members that serialize to the same value are grouped into a single schema
            // titled with the first name, so fall back to the rest of that group: the
            // summary may only be documented on one of them. The titled member wins if
            // it has a summary of its own. Grouping is by serialized value, which a
            // custom converter can make differ from the CLR values, so prefer the group
            // recorded by the schema generator and only reconstruct it from equal CLR
            // values for schemas that did not come from there.
            IEnumerable<FieldInfo> candidates;
            if (EnumMemberSchemaGroups.TryGet(memberSchema, out var group))
            {
                candidates = group;
            }
            else
            {
                var value = field.GetValue(null);
                candidates = new[] { field }.Concat(
                    enumType
                        .GetFields(BindingFlags.Public | BindingFlags.Static)
                        .Where(alias => alias != field && Equals(alias.GetValue(null), value)));
            }

            foreach (var candidate in candidates)
            {
                var fieldMemberName = XmlCommentsNodeNameHelper.GetMemberNameForFieldOrProperty(candidate);

                if (_xmlDocMembers.TryGetValue(fieldMemberName, out var memberNode) &&
                    memberNode.SelectFirstChild("summary") is { } summaryNode)
                {
                    memberSchema.Description = XmlCommentsTextHelper.Humanize(summaryNode.InnerXml, _options?.XmlCommentEndOfLine);
                    break;
                }
            }
        }
    }

    private void ApplyTypeTags(IOpenApiSchema schema, SchemaFilterContext context)
    {
        var typeMemberName = XmlCommentsNodeNameHelper.GetMemberNameForType(context.Type);

        if (!_xmlDocMembers.TryGetValue(typeMemberName, out var memberNode)) return;

        var typeSummaryNode = memberNode.SelectFirstChild("summary");

        if (typeSummaryNode != null && (context.MemberInfo is null || schema.Description is null))
        {
            // For a member's schema the type's summary is only a fallback: it must not
            // overwrite a description a member's summary has already provided, such as by
            // an XmlCommentsSchemaFilter for another XML comments file when comments are
            // included from multiple assemblies.
            // See https://github.com/domaindrivendev/Swashbuckle.AspNetCore/issues/3240.
            schema.Description = XmlCommentsTextHelper.Humanize(typeSummaryNode.InnerXml, _options?.XmlCommentEndOfLine);
        }
    }

    private void ApplyMemberTags(IOpenApiSchema schema, SchemaFilterContext context)
    {
        var fieldOrPropertyMemberName = XmlCommentsNodeNameHelper.GetMemberNameForFieldOrProperty(context.MemberInfo);

        var recordTypeName = XmlCommentsNodeNameHelper.GetMemberNameForType(context.MemberInfo.DeclaringType);

        if (_xmlDocMembers.TryGetValue(recordTypeName, out var recordTypeNode))
        {
            XPathNavigator recordDefaultConstructorProperty = recordTypeNode.SelectFirstChildWithAttribute("param", "name", context.MemberInfo.Name);

            if (recordDefaultConstructorProperty != null)
            {
                var summaryNode = recordDefaultConstructorProperty.Value;
                if (summaryNode != null)
                {
                    schema.Description = XmlCommentsTextHelper.Humanize(summaryNode, _options?.XmlCommentEndOfLine);
                }

                if (schema is OpenApiSchema concrete)
                {
                    var example = recordDefaultConstructorProperty.GetAttribute("example");
                    if (!string.IsNullOrEmpty(example))
                    {
                        TrySetExample(concrete, context, example);
                    }
                }
            }
        }

        if (_xmlDocMembers.TryGetValue(fieldOrPropertyMemberName, out var fieldOrPropertyNode))
        {
            var summaryNode = fieldOrPropertyNode.SelectFirstChild("summary");
            if (summaryNode != null)
            {
                schema.Description = XmlCommentsTextHelper.Humanize(summaryNode.InnerXml, _options?.XmlCommentEndOfLine);
            }

            if (schema is OpenApiSchema concrete)
            {
                var exampleNode = fieldOrPropertyNode.SelectFirstChild("example");
                TrySetExample(concrete, context, exampleNode?.Value);
            }
        }
    }

    private static void TrySetExample(OpenApiSchema schema, SchemaFilterContext context, string example)
    {
        if (example != null)
        {
            schema.Examples = [XmlCommentsExampleHelper.Create(context.SchemaRepository, schema, example)];
        }
    }
}
