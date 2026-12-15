namespace Simple.Finance.WebApi.Filters;

/// <summary>
/// Turns the validation exceptions of the Manager into HTTP answers.
/// The library rejects invalid data by throwing, and those are client errors, not server faults
/// </summary>
internal class DomainExceptionFilter(ILogger<DomainExceptionFilter> logger) : IExceptionFilter
{
    /// <summary>
    /// Rejections are logged as warnings: they are the caller's errors, not faults of the service
    /// </summary>
    private readonly ILogger<DomainExceptionFilter> logger = logger;

    /// <summary>
    /// Maps the exceptions the library validates with into a ProblemDetails answer: 400 for an
    /// invalid argument or operation, 501 for what it does not support. Any other exception is
    /// left untouched and becomes a 500, because that one really is a server fault
    /// </summary>
    public void OnException(ExceptionContext context)
    {
        var (status, title) = context.Exception switch
        {
            ArgumentException => (StatusCodes.Status400BadRequest, "Invalid argument"),
            InvalidOperationException => (StatusCodes.Status400BadRequest, "Invalid operation"),
            NotImplementedException => (StatusCodes.Status501NotImplemented, "Not supported"),
            _ => (0, string.Empty),
        };
        if (status == 0) return; // Anything else is a real fault, let it become a 500

        logger.LogWarning("Rejected {Method} {Path}: {Message}", context.HttpContext.Request.Method, context.HttpContext.Request.Path, context.Exception.Message);

        context.Result = new ObjectResult(new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = context.Exception.Message,
        })
        { StatusCode = status };
        context.ExceptionHandled = true;
    }
}
