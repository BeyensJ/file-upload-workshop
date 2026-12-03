using FileStorage.Domain.Primitives;
using Microsoft.AspNetCore.Mvc;

namespace FileStorage.Api.Middleware;

public sealed class DomainExceptionMiddleware(
    RequestDelegate next,
    ILogger<DomainExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (DomainException ex)
        {
            logger.LogWarning("Domain rule violation [{Code}]: {Message}", ex.Code, ex.Message);

            var statusCode = ex.ErrorType switch
            {
                DomainErrorType.NotFound => StatusCodes.Status404NotFound,
                DomainErrorType.Conflict => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest
            };

            var problem = new ProblemDetails
            {
                Status = statusCode,
                Title = ex.Code,
                Detail = ex.Message,
                Instance = context.Request.Path
            };
            problem.Extensions["code"] = ex.Code;

            context.Response.StatusCode = statusCode;
            await context.Response.WriteAsJsonAsync(problem);
        }
    }
}
