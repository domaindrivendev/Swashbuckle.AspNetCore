using Microsoft.AspNetCore.Mvc;

namespace Swashbuckle.AspNetCore.SwaggerGen.Test;

[Consumes("application/xml")]
public class FakeControllerWithConsumesAttribute
{
    [Consumes("application/json")]
    public void ActionConsumingJsonBody([FromBody] string param)
    { }

    [Consumes("application/x-www-form-urlencoded", "multipart/form-data")]
    public void ActionConsumingForm([FromForm] string param)
    { }

    public void ActionUsingControllerConsumes([FromBody] string param)
    { }
}
