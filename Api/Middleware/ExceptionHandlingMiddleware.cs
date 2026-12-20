using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using WildTracker.Application.Exceptions;

namespace WildTracker.Api.Middleware;

/// <summary>
/// Turns exceptions into RFC 9457 problem+json. Request-body validation errors never get here:
/// FluentValidation's auto-validation reports them through the ModelState (see Program.cs).
/// </summary>
public class ExceptionHandlingMiddleware
{
    private const string ProblemJson = "application/problem+json";

    // nginx convention for "the client closed the request"
    private const int ClientClosedRequest = 499;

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
        // the client went away: nothing to report and nobody to report it to
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            if (!context.Response.HasStarted)
                context.Response.StatusCode = ClientClosedRequest;
        }
        // once the body has started, a problem response can no longer be written
        catch (Exception ex) when (!context.Response.HasStarted)
        {
            var (status, detail) = Map(ex);

            if (status >= StatusCodes.Status500InternalServerError)
                _logger.LogError(ex, "Unhandled exception processing {Method} {Path}",
                    context.Request.Method, context.Request.Path);

            await WriteProblemAsync(context, status, detail);
        }
    }

    private static (int Status, string Detail) Map(Exception ex) => ex switch
    {
        NotFoundException     => (StatusCodes.Status404NotFound, ex.Message),
        ConflictException     => (StatusCodes.Status409Conflict, ex.Message),
        UnauthorizedException => (StatusCodes.Status401Unauthorized, ex.Message),

        // another request changed or deleted the row between reading and saving it
        DbUpdateConcurrencyException =>
            (StatusCodes.Status409Conflict, "The resource was changed or deleted by another request."),

        // two requests passed the "already exists" check at the same time; the unique index stopped the second one
        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } =>
            (StatusCodes.Status409Conflict, "A resource with the same unique value already exists."),

        // deleting something that other rows still point to (e.g. a user who wrote reports)
        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } } =>
            (StatusCodes.Status409Conflict, "The operation conflicts with related data."),

        _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred. Please try again later."),
    };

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
}
