using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NUnit.Framework;
using WildTracker.Api.Middleware;
using WildTracker.Application.Exceptions;

namespace WildTracker.Integration.Tests.API.Tests;

/// <summary>
/// The exception → problem+json mapping, tested directly (no HTTP server, no database),
/// including the branches that are hard to trigger through the API: FK/unique violations and cancelled requests.
/// </summary>
[TestFixture]
public class ExceptionMiddlewareTests
{
    private static DbUpdateException Db(string sqlState) =>
        new("save failed", new PostgresException("db error", "ERROR", "ERROR", sqlState));

    private static async Task<(DefaultHttpContext Context, JsonElement? Body)> RunAsync(
        Exception thrown, CancellationToken requestAborted = default)
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        context.RequestAborted = requestAborted;
        var middleware = new ExceptionHandlingMiddleware(_ => throw thrown, NullLogger<ExceptionHandlingMiddleware>.Instance);

        await middleware.Invoke(context);

        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        var text = await reader.ReadToEndAsync();
        return (context, text.Length == 0 ? null : JsonDocument.Parse(text).RootElement.Clone());
    }

    public static IEnumerable<TestCaseData> Mappings()
    {
        yield return new TestCaseData(new NotFoundException("no such animal"), 404, "no such animal", "15.5.5");
        yield return new TestCaseData(new ConflictException("already there"),   409, "already there",  "15.5.10");
        yield return new TestCaseData(new UnauthorizedException("bad login"),   401, "bad login",      "15.5.2");
        yield return new TestCaseData(new DbUpdateConcurrencyException("stale"), 409,
            "The resource was changed or deleted by another request.", "15.5.10");
        yield return new TestCaseData(Db(PostgresErrorCodes.UniqueViolation),     409,
            "A resource with the same unique value already exists.", "15.5.10");
        yield return new TestCaseData(Db(PostgresErrorCodes.ForeignKeyViolation), 409,
            "The operation conflicts with related data.", "15.5.10");
    }

    [TestCaseSource(nameof(Mappings))]
    public async Task Known_exceptions_become_problem_json_with_the_right_status(
        Exception thrown, int status, string detail, string section)
    {
        var (context, body) = await RunAsync(thrown);

        Assert.That(body, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(context.Response.StatusCode, Is.EqualTo(status));
            Assert.That(context.Response.ContentType, Does.StartWith("application/problem+json"));
            Assert.That(body!.Value.GetProperty("status").GetInt32(), Is.EqualTo(status));
            Assert.That(body.Value.GetProperty("detail").GetString(), Is.EqualTo(detail));
            Assert.That(body.Value.GetProperty("type").GetString(), Does.EndWith("#section-" + section));
        });
    }

    [Test]
    public async Task Unknown_database_error_is_a_500_and_does_not_leak_internals()
    {
        var (context, body) = await RunAsync(Db(PostgresErrorCodes.StringDataRightTruncation));

        Assert.Multiple(() =>
        {
            Assert.That(context.Response.StatusCode, Is.EqualTo(500));
            Assert.That(body!.Value.GetProperty("detail").GetString(), Does.Not.Contain("db error").And.Not.Contain("save failed"));
            Assert.That(body.Value.GetProperty("type").GetString(), Does.EndWith("#section-15.6.1"));
        });
    }

    [Test]
    public async Task Unexpected_exception_is_a_500_with_a_generic_message()
    {
        var (context, body) = await RunAsync(new InvalidOperationException("secret connection string"));

        Assert.Multiple(() =>
        {
            Assert.That(context.Response.StatusCode, Is.EqualTo(500));
            Assert.That(body!.Value.GetProperty("detail").GetString(), Does.Not.Contain("secret"));
        });
    }

    [Test]
    public async Task Cancellation_after_the_client_disconnected_gives_499_and_no_body()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var (context, body) = await RunAsync(new OperationCanceledException(cts.Token), cts.Token);

        Assert.Multiple(() =>
        {
            Assert.That(context.Response.StatusCode, Is.EqualTo(499));
            Assert.That(body, Is.Null);
        });
    }

    [Test]
    public async Task Cancellation_while_the_client_is_still_connected_is_a_server_error()
    {
        var (context, _) = await RunAsync(new OperationCanceledException("timeout inside the server"));

        Assert.That(context.Response.StatusCode, Is.EqualTo(500));
    }

    [Test]
    public async Task Request_that_succeeds_is_left_untouched()
    {
        var context = new DefaultHttpContext();
        var middleware = new ExceptionHandlingMiddleware(
            c => { c.Response.StatusCode = 204; return Task.CompletedTask; },
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        await middleware.Invoke(context);

        Assert.That(context.Response.StatusCode, Is.EqualTo(204));
    }
}
