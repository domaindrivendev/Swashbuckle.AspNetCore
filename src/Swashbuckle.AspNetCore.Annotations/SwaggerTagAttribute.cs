namespace Swashbuckle.AspNetCore.Annotations;

/// <summary>
/// Adds Tag metadata for the tags applied to a controller's actions.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
public class SwaggerTagAttribute(string description = null, string externalDocsUrl = null) : Attribute
{

    /// <summary>
    /// A short description for the tag. GFM syntax can be used for rich text representation.
    /// </summary>
    public string Description { get; } = description;

    /// <summary>
    /// A URL for additional external documentation. Value MUST be in the format of a URL.
    /// </summary>
    public string ExternalDocsUrl { get; } = externalDocsUrl;
}
