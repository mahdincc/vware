namespace VWare.SnappShop.Service.Infrastructure;

public class ControllerBase : Microsoft.AspNetCore.Mvc.ControllerBase
{
    protected ControllerBase() : base() { }

    protected Microsoft.AspNetCore.Mvc.IActionResult FluentResult<T>(FluentResults.Result<T> result)
    {
        if (result.IsSuccess)
        {
            return Ok(value: result);
        }
        else
        {
            return BadRequest(error: result.ToResult());
        }
    }
}

