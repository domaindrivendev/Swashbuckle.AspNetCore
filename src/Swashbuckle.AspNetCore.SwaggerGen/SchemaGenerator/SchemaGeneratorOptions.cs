using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.OpenApi;

namespace Swashbuckle.AspNetCore.SwaggerGen;

public class SchemaGeneratorOptions
{
    public SchemaGeneratorOptions()
    {
        CustomTypeMappings = new Dictionary<Type, Func<IOpenApiSchema>>();
        SchemaIdSelector = DefaultSchemaIdSelector;
        SubTypesSelector = DefaultSubTypesSelector;
        DiscriminatorNameSelector = DefaultDiscriminatorNameSelector;
        DiscriminatorValueSelector = DefaultDiscriminatorValueSelector;
        DiscriminatorDefaultMappingSelector = DefaultDiscriminatorDefaultMappingSelector;
        SchemaFilters = [];
    }

    public IDictionary<Type, Func<IOpenApiSchema>> CustomTypeMappings { get; set; }

    public bool UseInlineDefinitionsForEnums { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether enum schemas should be generated using the
    /// <c>oneOf</c> construct with a single-value <c>enum</c> for each member, as described by the
    /// annotated enumerations pattern in OpenAPI 3.1, instead of a single <c>enum</c> array.
    /// The complete <c>enum</c> array is kept on the parent schema alongside the
    /// <c>oneOf</c>, so tools that only read the parent (such as Swagger UI's parameter
    /// dropdown) still offer every value. Each member schema is titled with the member
    /// name and, if the member is annotated with
    /// <see cref="System.ComponentModel.DescriptionAttribute"/>, described by its description.
    /// When XML comments are included, the summary of each enum member is used as its description.
    /// </summary>
    public bool UseOneOfForEnums { get; set; }

    public Func<Type, string> SchemaIdSelector { get; set; }

    public bool IgnoreObsoleteProperties { get; set; }

    public bool UseAllOfForInheritance { get; set; }

    public bool UseOneOfForPolymorphism { get; set; }

    public Func<Type, IEnumerable<Type>> SubTypesSelector { get; set; }

    public Func<Type, string> DiscriminatorNameSelector { get; set; }

    public Func<Type, string> DiscriminatorValueSelector { get; set; }

    /// <summary>
    /// Gets or sets a function that returns the type whose schema should be used to validate a polymorphic payload
    /// when the discriminator property is not present, or has a value that is not in the discriminator mapping.
    /// </summary>
    /// <remarks>
    /// The selected type is emitted as the <c>defaultMapping</c> of the discriminator, which is only supported by
    /// OpenAPI 3.2. Return <see langword="null"/> to not emit a default mapping.
    /// </remarks>
    public Func<Type, Type> DiscriminatorDefaultMappingSelector { get; set; }

    public bool UseAllOfToExtendReferenceSchemas { get; set; }

    public bool SupportNonNullableReferenceTypes { get; set; }

    public bool NonNullableReferenceTypesAsRequired { get; set; }

    public IList<ISchemaFilter> SchemaFilters { get; set; }

    private string DefaultSchemaIdSelector(Type modelType)
    {
        if (modelType.IsArray && IsCompilerGenerated(modelType.GetElementType()))
        {
            // Build the ID from the element type, as its name contains characters that are not valid in a schema ID.
            var rank = modelType.GetArrayRank();
            return DefaultSchemaIdSelector(modelType.GetElementType()) + (rank == 1 ? "Array" : $"Array{rank}D");
        }

        if (!modelType.IsConstructedGenericType)
        {
            return GetSchemaIdName(modelType).Replace("[]", "Array");
        }

        var prefix = modelType.GetGenericArguments()
            .Select(DefaultSchemaIdSelector)
            .Aggregate((previous, current) => previous + current);

        return prefix + GetSchemaIdName(modelType).Split('`').First();
    }

    private static bool IsCompilerGenerated(Type type)
    {
        while (type.IsArray)
        {
            type = type.GetElementType();
        }

        return type.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false);
    }

    private static string GetSchemaIdName(Type modelType)
    {
        // The names of compiler-generated types (such as anonymous types) contain characters
        // that are not allowed in the keys of the schemas of an OpenAPI document, e.g. "<>f__AnonymousType0`1".
        if (IsCompilerGenerated(modelType))
        {
            var match = Regex.Match(modelType.Name, @"AnonymousType\d+", RegexOptions.None, TimeSpan.FromSeconds(1));

            if (match.Success)
            {
                return match.Value + modelType.Name.Substring(match.Index + match.Length);
            }
        }

        return modelType.Name;
    }

    private IEnumerable<Type> DefaultSubTypesSelector(Type baseType)
        => baseType.Assembly.GetTypes().Where(type => type.IsSubclassOf(baseType) && !type.ContainsGenericParameters);

    private string DefaultDiscriminatorNameSelector(Type baseType) => null;

    private string DefaultDiscriminatorValueSelector(Type subType) => null;

    private Type DefaultDiscriminatorDefaultMappingSelector(Type baseType) => null;
}
