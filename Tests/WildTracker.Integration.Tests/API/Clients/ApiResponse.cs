using System.Net;
using System.Text.Json;

namespace WildTracker.Integration.Tests.API.Clients;

/// <summary>
/// Snapshot of an HTTP response. The body is read eagerly so assertions and failure
/// messages can always show what the API actually returned.
/// </summary>
public class ApiResponse
{
    protected ApiResponse(HttpResponseMessage response, string rawBody)
    {
        StatusCode  = response.StatusCode;
        ContentType = response.Content.Headers.ContentType?.MediaType;
        Location    = response.Headers.Location;
        RawBody     = rawBody;
    }

    public HttpStatusCode StatusCode { get; }
    public string? ContentType { get; }
    public Uri? Location { get; }
    public string RawBody { get; }

    /// <summary>Body parsed as problem details, regardless of the Content-Type header (that is asserted separately).</summary>
    public ApiProblem Problem
    {
        get
        {
            try
            {
                return JsonSerializer.Deserialize<ApiProblem>(RawBody, JsonDefaults.Options)
                       ?? throw new JsonException("empty body");
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException($"Expected a problem details body but got {Describe()}", ex);
            }
        }
    }

    public string Describe() => $"{(int)StatusCode} {StatusCode} [{ContentType ?? "no content"}] {RawBody}";

    public override string ToString() => Describe();

    public static async Task<ApiResponse> FromAsync(HttpResponseMessage response) =>
        new(response, await response.Content.ReadAsStringAsync());
}

public sealed class ApiResponse<T> : ApiResponse
{
    private ApiResponse(HttpResponseMessage response, string rawBody) : base(response, rawBody) { }

    /// <summary>Deserialized success body. Throws with the full response when the call did not succeed.</summary>
    public T Body => (int)StatusCode is >= 200 and < 300 && RawBody.Length > 0
        ? JsonSerializer.Deserialize<T>(RawBody, JsonDefaults.Options)!
        : throw new InvalidOperationException($"Expected {typeof(T).Name} body but got {Describe()}");

    public new static async Task<ApiResponse<T>> FromAsync(HttpResponseMessage response) =>
        new(response, await response.Content.ReadAsStringAsync());
}
