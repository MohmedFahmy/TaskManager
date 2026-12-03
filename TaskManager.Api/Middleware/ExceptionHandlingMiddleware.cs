using Microsoft.AspNetCore.Mvc;
using TaskManager.Api.Exceptions;

namespace TaskManager.Api.Middleware;

/// One central place that turns exceptions into clean JSON (ProblemDetails) responses.
public class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        try
        {
            await next(ctx);
        }
        catch (Exception ex)
        {
            var (status, title) = ex switch
            {
                NotFoundException => (StatusCodes.Status404NotFound, "Not found"),
                ConflictException => (StatusCodes.Status409Conflict, "Conflict"),
                UnauthorizedAppException => (StatusCodes.Status401Unauthorized, "Unauthorized"),
                _ => (StatusCodes.Status500InternalServerError, "Server error")
            };

            if (status == 500)
                logger.LogError(ex, "Unhandled exception on {Method} {Path}", ctx.Request.Method, ctx.Request.Path);
            else
                logger.LogWarning("Handled {Type} on {Method} {Path}: {Message}",
                    ex.GetType().Name, ctx.Request.Method, ctx.Request.Path, ex.Message);

            ctx.Response.StatusCode = status;
            ctx.Response.ContentType = "application/problem+json";
            var problem = new ProblemDetails
            {
                Status = status,
                Title = title,
                // never leak internal exception details for 500
                Detail = status == 500 ? "An unexpected error occurred." : ex.Message,
                Instance = ctx.Request.Path
            };
            await ctx.Response.WriteAsJsonAsync(problem);
        }
    }
}
