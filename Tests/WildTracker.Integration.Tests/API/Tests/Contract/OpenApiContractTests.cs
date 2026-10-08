using System.Net;
using System.Text.Json.Nodes;
using NUnit.Framework;
using WildTracker.Integration.Tests.API.Assertions;

namespace WildTracker.Integration.Tests.API.Tests.Contract;

/// <summary>
/// The OpenAPI document is the contract the React frontend codes against.
/// Any change to routes, parameters or DTO shapes shows up as a snapshot diff that has to be approved on purpose.
/// </summary>
[TestFixture]
public class OpenApiContractTests : ApiTestBase
{
    private const string DocumentPath = "/openapi/v1.json";

    [Test]
    public async Task OpenApi_document_matches_approved_snapshot()
    {
        var json = await GetDocumentAsync();

        Snapshot.MatchJson(json, "openapi-v1");
    }

    [Test]
    public async Task OpenApi_document_is_public()
    {
        var response = await Anonymous.Http.GetAsync(DocumentPath);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [TestCase("/api/auth/login",                         "post")]
    [TestCase("/api/auth/register",                      "post")]
    [TestCase("/api/animals",                            "get")]
    [TestCase("/api/animals/search",                     "get")]
    [TestCase("/api/animals/{id}",                       "put")]
    [TestCase("/api/animals/{id}/movement",              "get")]
    [TestCase("/api/reports",                            "get")]
    [TestCase("/api/reports/{id}/approve",               "post")]
    [TestCase("/api/reports/{reportId}/notes/{noteId}",  "delete")]
    [TestCase("/api/users/{id}/role",                    "put")]
    [TestCase("/api/stats/by-month",                     "get")]
    public async Task Endpoint_used_by_frontend_is_documented(string path, string method)
    {
        var paths = JsonNode.Parse(await GetDocumentAsync())!["paths"]!.AsObject();

        Assert.That(paths.ContainsKey(path), Is.True, $"'{path}' is missing from the OpenAPI document");
        Assert.That(paths[path]!.AsObject().ContainsKey(method), Is.True, $"'{method.ToUpper()} {path}' is not documented");
    }

    private static async Task<string> GetDocumentAsync()
    {
        var response = await Anonymous.Http.GetAsync(DocumentPath);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }
}
