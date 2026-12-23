using System.ComponentModel.DataAnnotations;

namespace Swashbuckle.AspNetCore.TestSupport;

#nullable enable

public class TypeWithObjectReferences
{
    public required ComplexType Primary { get; set; }

    public required ComplexType? Secondary { get; set; }

    [Required]
    public ComplexType? Validated { get; set; }

    public IntEnum? Status { get; set; }
}
