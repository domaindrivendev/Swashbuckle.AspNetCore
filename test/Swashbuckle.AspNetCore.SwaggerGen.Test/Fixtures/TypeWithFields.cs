using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Swashbuckle.AspNetCore.SwaggerGen.Test;

#pragma warning disable CA1051 // Do not declare visible instance fields

public class TypeWithFieldsBase
{
    public int BaseField;
}

public class TypeWithFields : TypeWithFieldsBase
{
    public const int Constant = 1;

    public static int StaticField;

    [Range(1, 5)]
    public int Field;

    [JsonInclude]
    public string FieldWithJsonInclude;

    [JsonIgnore]
    public string FieldWithJsonIgnore;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string FieldWithJsonIgnoreConditionWhenWritingNull;

    [JsonPropertyName("renamed-field")]
    public string FieldWithJsonPropertyName;

    [JsonRequired]
    public int FieldWithJsonRequired;

    public readonly int ReadOnlyField;

    [JsonInclude]
    public readonly int ReadOnlyFieldWithJsonInclude;

    public string Property { get; set; }
}

public class TypeWithFieldSetViaConstructor(int field)
{
    public readonly int Field = field;
}

public class TypeWithExtensionDataField
{
    public int Field;

    [JsonExtensionData]
    public Dictionary<string, object> ExtensionData;
}
