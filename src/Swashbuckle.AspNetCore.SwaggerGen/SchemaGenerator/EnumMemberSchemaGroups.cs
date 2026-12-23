using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.OpenApi;

namespace Swashbuckle.AspNetCore.SwaggerGen;

/// <summary>
/// Remembers which enum fields were grouped into a single annotated member schema.
/// </summary>
/// <remarks>
/// Members are grouped by their serialized JSON value, which only the schema generator
/// knows: a custom converter can serialize distinct CLR values identically. The XML
/// comments filter needs the whole group to find a summary documented on any member of
/// it, so the generator records the group against the member schema instance instead of
/// the filter having to guess the serialized values again.
/// </remarks>
internal static class EnumMemberSchemaGroups
{
    private static readonly ConditionalWeakTable<OpenApiSchema, FieldInfo[]> Groups = new();

    public static void Register(OpenApiSchema memberSchema, FieldInfo[] fields)
        => Groups.AddOrUpdate(memberSchema, fields);

    public static bool TryGet(OpenApiSchema memberSchema, out FieldInfo[] fields)
        => Groups.TryGetValue(memberSchema, out fields);
}
