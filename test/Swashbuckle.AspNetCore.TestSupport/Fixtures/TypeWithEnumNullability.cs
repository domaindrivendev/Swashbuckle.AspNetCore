using System.ComponentModel.DataAnnotations;

namespace Swashbuckle.AspNetCore.TestSupport;

public class TypeWithEnumNullability
{
    public IntEnum Value { get; set; }

    public IntEnum? NullableValue { get; set; }

    public LongEnum? OtherNullableValue { get; set; }

    [Required]
    public IntEnum? RequiredNullableValue { get; set; }

    public IntEnum?[] NullableItems { get; set; }

    public Dictionary<string, IntEnum?> NullableValues { get; set; }

    public Dictionary<string, IntEnum> Values { get; set; }
}
