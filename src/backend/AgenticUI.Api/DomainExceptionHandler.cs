using AgenticUI.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace AgenticUI.Api;

/// <summary>Turns violated business rules into ProblemDetails responses.</summary>
public sealed class DomainExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not DomainException domainException) return false;

        var status = domainException.Code switch
        {
            "approval_not_found" => StatusCodes.Status404NotFound,
            "concurrent_change" => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest
        };
        context.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = "Business rule violation",
                Detail = domainException.Message,
                Extensions = { ["code"] = domainException.Code }
            }
        });
    }
}
