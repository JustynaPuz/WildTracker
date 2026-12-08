using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using WildTracker.Application.Exceptions;

namespace WildTracker.API.Middleware;

public class ExceptionHandlingMiddleware
{
    private const string ProblemJson = "application/problem+json";

    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next   = next;
        _logger = logger;
    }

    public async Task Invoke(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (NotFoundException ex)
        {
            await WriteProblemAsync(context, StatusCodes.Status404NotFound, ex.Message);
        }
        catch (ConflictException ex)
        {
            await WriteProblemAsync(context, StatusCodes.Status409Conflict, ex.Message);
        }
        catch (UnauthorizedException ex)
        {
            await WriteProblemAsync(context, StatusCodes.Status401Unauthorized, ex.Message);
        }
        catch (ValidationException ex)
        {
            await WriteValidationProblemAsync(context, ex);
        }
        catch (DbUpdateConcurrencyException)
        {
            // another request changed or deleted the row between reading and saving it
            await WriteProblemAsync(context, StatusCodes.Status409Conflict,
                "The resource was changed or deleted by another request.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // two requests passed the "already exists" check at the same time; the unique index stopped the second one
            await WriteProblemAsync(context, StatusCodes.Status409Conflict,
                "A resource with the same unique value already exists.");
        }
        catch (Exception ex)
        {
            // once the body has started, a problem response can no longer be written
            if (context.Response.HasStarted) throw;

            _logger.LogError(ex, "Unhandled exception processing {Method} {Path}",
                context.Request.Method, context.Request.Path);

            await WriteProblemAsync(context, StatusCodes.Status500InternalServerError,
                "An unexpected error occurred. Please try again later.");
        }
    }

    private static Task WriteProblemAsync(HttpContext context, int status, string detail)
    {
        var problem = new ProblemDetails
        {
            // RFC 9110: 4xx are described in section 15.5.x, 5xx in 15.6.x
            Type   = status >= 500
                ? $"https://tools.ietf.org/html/rfc9110#section-15.6.{status - 499}"
                : $"https://tools.ietf.org/html/rfc9110#section-15.5.{status - 399}",
            Title  = ReasonPhrases.GetReasonPhrase(status),
            Status = status,
            Detail = detail,
        };

        context.Response.StatusCode = status;
        // WriteAsJsonAsync overwrites Response.ContentType, so the problem type has to be passed in here
        return context.Response.WriteAsJsonAsync(problem, options: null, contentType: ProblemJson);
    }

    private static Task WriteValidationProblemAsync(HttpContext context, ValidationException ex)
    {
        var errors = ex.Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(
                g => g.Key,
                g => g.Select(e => e.ErrorMessage).ToArray());

        var problem = new ValidationProblemDetails(errors)
        {
            Type   = "https://tools.ietf.org/html/rfc9110#section-15.5.1",
            Title  = "One or more validation errors occurred.",
            Status = StatusCodes.Status400BadRequest,
        };

        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return context.Response.WriteAsJsonAsync(problem, options: null, contentType: ProblemJson);
    }
}
