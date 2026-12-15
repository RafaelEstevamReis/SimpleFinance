namespace Simple.Finance.WebApi.Controllers;

/// <summary>
/// Public endpoints, no Key required
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/[controller]")]
[Produces("application/json")]
public class HelloController(ILogger<HelloController> logger) : ControllerBase
{
    /// <summary>
    /// Liveness check, also reports the running version
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(HelloResponse), StatusCodes.Status200OK)]
    public ActionResult<HelloResponse> Get()
    {
        logger.LogInformation("HelloWorld requested");

        return new HelloResponse
        {
            Message = "Hello World",
            Service = ApiInfo.Title,
            Version = ApiInfo.Version,
            UtcNow = DateTime.UtcNow,
        };
    }
}
