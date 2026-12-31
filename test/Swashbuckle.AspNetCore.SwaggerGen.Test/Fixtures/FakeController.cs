using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Swashbuckle.AspNetCore.Annotations;
using Swashbuckle.AspNetCore.SwaggerGen.Test.Fixtures;
using Swashbuckle.AspNetCore.TestSupport;

namespace Swashbuckle.AspNetCore.SwaggerGen.Test;

public class FakeController
{
    public void ActionWithNoParameters()
    { }

    public void ActionWithParameter(string param)
    { }

    public void ActionWithMultipleParameters(string param1, int param2)
    { }

    [HttpGet(Name = "SomeRouteName")]
    public void ActionWithRouteNameMetadata()
    { }

    [Obsolete]
    public void ActionWithObsoleteAttribute()
    { }

    public void ActionWithParameterWithBindNeverAttribute([BindNever] string param)
    { }

    public void ActionWithParameterWithRequiredAttribute([Required] string param)
    { }

    public void ActionWithParameterWithCustomDataTypeAttribute([DataType("uuid")] string param)
    { }

    public void ActionWithParameterWithBindRequiredAttribute([BindRequired] string param)
    { }

    public void ActionWithIntParameter(int param)
    { }

    public void ActionWithIntParameterWithRangeAttribute([Range(1, 12)] int param)
    { }

    public void ActionWithIntParameterWithDefaultValue(int param = 1)
    { }

    public void ActionWithIntParameterWithDefaultValueAttribute([DefaultValue(3)] int param)
    { }

    public void ActionWithEnumParameterWithDefaultValueAttribute([DefaultValue(DayOfWeek.Thursday)] DayOfWeek param)
    { }

    public void ActionWithIntFromQueryParameter([FromQuery] int param)
    { }

    public void ActionWithIntParameterWithRequiredAttribute([Required] int param)
    { }

    public void ActionWithIntParameterWithSwaggerIgnoreAttribute([SwaggerIgnore] int param)
    { }

    /// <summary>The parent.</summary>
    public interface IParentQueryModel
    {
        /// <summary>The parent value.</summary>
        [Required]
        string ParentValue { get; set; }
    }

    /// <summary>The child.</summary>
    public interface IChildQueryModel : IParentQueryModel
    {
        /// <summary>The child value.</summary>
        string Value { get; set; }
    }

    public void ActionWithInheritedInterfaceQueryModel([FromQuery] IChildQueryModel param)
    { }

    public void ActionWithAcceptFromHeaderParameter([FromHeader] string accept, string param)
    { }

    public void ActionWithContentTypeFromHeaderParameter([FromHeader(Name = "Content-Type")] string contentType, string param)
    { }

    public void ActionWithAuthorizationFromHeaderParameter([FromHeader] string authorization, string param)
    { }

    public void ActionWithObjectParameter(XmlAnnotatedType param)
    { }

    public class TypeWithRequiredProperty
    {
        public required string RequiredProperty { get; set; }
    }

    public void ActionWithRequiredMember(TypeWithRequiredProperty param)
    { }

    public class TypeWithNestedRequiredProperty
    {
        [Required]
        public string Prop { get; set; }

        public string Free { get; set; }
    }

    public class TypeWithOptionalAndRequiredNestedTypes
    {
        public TypeWithNestedRequiredProperty Optional { get; set; }

        [Required]
        public TypeWithNestedRequiredProperty Mandatory { get; set; }

        [FromQuery(Name = "renamed")]
        public TypeWithNestedRequiredProperty OptionalRenamed { get; set; }

        [Required]
        public string Other { get; set; }
    }

    public void ActionWithNestedTypesFromQuery([FromQuery] TypeWithOptionalAndRequiredNestedTypes param)
    { }

    public void ActionWithNestedTypesFromForm([FromForm] TypeWithOptionalAndRequiredNestedTypes param)
    { }

#nullable enable
    public class TypeWithNullableAnnotatedNestedTypes
    {
        public TypeWithNestedRequiredProperty NonNullable { get; set; } = null!;

        public TypeWithNestedRequiredProperty? Nullable { get; set; }
    }
#nullable restore

    public class TypeWithDottedBinderName
    {
        public TypeWithNestedRequiredProperty Optional { get; set; }

        [Required]
        [FromQuery(Name = "Optional.Free")]
        public string Other { get; set; }
    }

    public void ActionWithNullableAnnotatedNestedTypesFromQuery([FromQuery] TypeWithNullableAnnotatedNestedTypes param)
    { }

    public void ActionWithDottedBinderNameFromQuery([FromQuery] TypeWithDottedBinderName param)
    { }

    public record RecordWithNestedTypes(
        [Required] TypeWithNestedRequiredProperty Mandatory,
        TypeWithNestedRequiredProperty Optional);

    [ModelMetadataType(typeof(TypeWithNestedTypesMetadata))]
    public class TypeWithNestedTypesInMetadataType
    {
        public TypeWithNestedRequiredProperty Mandatory { get; set; }

        public TypeWithNestedRequiredProperty Optional { get; set; }
    }

    public class TypeWithNestedTypesMetadata
    {
        [Required]
        public TypeWithNestedRequiredProperty Mandatory { get; set; }
    }

    public class TypeWithInheritedNestedTypes
    {
        public TypeWithNestedRequiredProperty Mandatory { get; set; }

        public TypeWithNestedRequiredProperty Optional { get; set; }
    }

    [ModelMetadataType(typeof(TypeWithNestedTypesMetadata))]
    public class DerivedTypeWithNestedTypesInMetadataType : TypeWithInheritedNestedTypes
    { }

    public record BaseRecordWithNestedTypes(
        TypeWithNestedRequiredProperty Mandatory,
        TypeWithNestedRequiredProperty Optional);

    public record DerivedRecordWithNestedTypes(
        [Required] TypeWithNestedRequiredProperty Mandatory,
        TypeWithNestedRequiredProperty Optional) : BaseRecordWithNestedTypes(Mandatory, Optional);

    [ModelMetadataType(typeof(TypeWithNestedTypeRenamedInMetadataTypeMetadata))]
    public class TypeWithNestedTypeRenamedInMetadataType
    {
        public TypeWithNestedRequiredProperty Optional { get; set; }
    }

    public class TypeWithNestedTypeRenamedInMetadataTypeMetadata
    {
        [FromQuery(Name = "renamed")]
        public TypeWithNestedRequiredProperty Optional { get; set; }
    }

    public void ActionWithNestedTypeRenamedInMetadataTypeFromQuery([FromQuery] TypeWithNestedTypeRenamedInMetadataType param)
    { }

    public void ActionWithRecordNestedTypesFromQuery([FromQuery] RecordWithNestedTypes param)
    { }

    public void ActionWithMetadataTypeNestedTypesFromQuery([FromQuery] TypeWithNestedTypesInMetadataType param)
    { }

    public void ActionWithDerivedMetadataTypeNestedTypesFromQuery([FromQuery] DerivedTypeWithNestedTypesInMetadataType param)
    { }

    public void ActionWithDerivedRecordNestedTypesFromQuery([FromQuery] DerivedRecordWithNestedTypes param)
    { }

    [Consumes("application/someMediaType")]
    public void ActionWithConsumesAttribute(string param)
    { }

    public int ActionWithReturnValue()
    {
        throw new NotImplementedException();
    }

    public IAsyncEnumerable<TestDto> ActionWithAsyncEnumerableReturnValue()
    {
        throw new NotImplementedException();
    }

    [Produces("application/someMediaType")]
    public int ActionWithProducesAttribute()
    {
        throw new NotImplementedException();
    }

    [ProducesResponseType(typeof(FileContentResult), 200, "application/zip")]
    public FileContentResult ActionWithFileResult()
    {
        throw new NotImplementedException();
    }

    [SwaggerIgnore]
    public void ActionWithSwaggerIgnoreAttribute()
    { }

    public void ActionHavingIFormFileParamWithFromFormAttribute([FromForm] IFormFile fileUpload)
    { }

    public void ActionHavingFromFormAttributeButNotWithIFormFile([FromForm] string param1, IFormFile param2)
    { }
    public void ActionHavingFromFormAttributeWithSwaggerIgnore([FromForm] SwaggerIngoreAnnotatedType param1)
    { }
    public void ActionHavingEnum(IntEnum param1)
    { }
    public void ActionHavingFromFormObjectAndString([FromForm] SwaggerIngoreAnnotatedType param1, [FromForm] string param2)
    { }
    public void ActionHavingFromFormObjectWithArrayProperty([FromForm] TypeWithArrayProperty param1)
    { }

    public class FormItem
    {
        public int Id { get; set; }

        [Required]
        public string Name { get; set; }
    }

    public void ActionHavingNamedFromFormParameters([FromForm(Name = "Id")] int id, [FromForm(Name = "ChildItem")] FormItem childItem)
    { }

    public void ActionHavingNamedFromFormObject([FromForm(Name = "Child")] FormItem child)
    { }

    public void ActionHavingFromFormObjectWithoutName([FromForm] FormItem item)
    { }

    public void ActionHavingFromFormObjectWithEmptyName([FromForm(Name = "")] FormItem item)
    { }

    public void ActionHavingFromFormObjectWithBindPrefix([FromForm, Bind(Prefix = "Pre")] FormItem item)
    { }

    public class FormOrder
    {
        public int Id { get; set; }

        public FormItem Item { get; set; }
    }

    public void ActionHavingNamedFromFormObjectWithNestedObject([FromForm(Name = "Order")] FormOrder order)
    { }

    public class FormUpload
    {
        public string Title { get; set; }

        public IFormFile File { get; set; }
    }

    public void ActionHavingNamedFromFormObjectWithFormFile([FromForm(Name = "Doc")] FormUpload upload)
    { }

    [FromForm(Name = "Bound")]
    public FormItem BoundFormItem { get; set; }

    public class BaseQueryModel
    {
        public string Code { get; set; }
    }

    public class QueryModelWithHiddenPropertyOfDifferentType : BaseQueryModel
    {
        public new int Code { get; set; }
    }

    public class QueryModelWithHiddenPropertyOfSameType : BaseQueryModel
    {
        public new string Code { get; set; }
    }

    public void ActionWithFromQueryHiddenPropertyModel([FromQuery] QueryModelWithHiddenPropertyOfDifferentType query)
    { }

    public void ActionWithFromQuerySameTypeHiddenPropertyModel([FromQuery] QueryModelWithHiddenPropertyOfSameType query)
    { }
}
