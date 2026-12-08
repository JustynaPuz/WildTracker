using System.Net;
using System.Text.Json;
using NUnit.Framework;
using WildTracker.Domain.Enums;
using WildTracker.Integration.Tests.API.Assertions;
using WildTracker.Integration.Tests.API.Clients;

namespace WildTracker.Integration.Tests.API.Tests.Pagination;

/// <summary>
/// Paging contract shared by GET /api/animals/search and GET /api/reports.
/// Out-of-range values are clamped (page ≥ 1, 1 ≤ pageSize ≤ 100) and the response metadata
/// must describe the page that was actually returned.
/// Metadata is read from the raw JSON: PagedResult.TotalPages is computed client-side on deserialization
/// and would hide what the server sent.
/// </summary>
[TestFixture]
public class PagingEdgeCaseTests : ApiTestBase
{
    private const int MaxPageSize = 100;

    public enum Resource { Animals, Reports }

    [Test]
    public async Task Regular_page_metadata_is_consistent([Values] Resource resource)
    {
        var page = await FetchAsync(resource, "page=1&pageSize=5");

        ApiAssert.Status(page.Response, HttpStatusCode.OK);
        Assert.Multiple(() =>
        {
            Assert.That(page.ItemCount, Is.EqualTo(Math.Min(5, page.TotalCount)));
            Assert.That(page.Page, Is.EqualTo(1));
            Assert.That(page.PageSize, Is.EqualTo(5));
            Assert.That(page.TotalPages, Is.EqualTo(ExpectedTotalPages(page.TotalCount, 5)));
            Assert.That(page.LinkHref("last"), Does.Contain($"page={page.TotalPages}"));
        });
    }

    [Test]
    public async Task Defaults_are_page_1_size_20([Values] Resource resource)
    {
        var page = await FetchAsync(resource, query: null);

        ApiAssert.Status(page.Response, HttpStatusCode.OK);
        Assert.Multiple(() =>
        {
            Assert.That(page.Page, Is.EqualTo(1));
            Assert.That(page.PageSize, Is.EqualTo(20));
            Assert.That(page.ItemCount, Is.EqualTo(Math.Min(20, page.TotalCount)));
        });
    }

    [Test]
    public async Task Too_large_page_size_is_capped_at_100([Values] Resource resource)
    {
        var page = await FetchAsync(resource, "pageSize=1000");

        ApiAssert.Status(page.Response, HttpStatusCode.OK);
        Assert.Multiple(() =>
        {
            Assert.That(page.ItemCount, Is.LessThanOrEqualTo(MaxPageSize));
            Assert.That(page.PageSize, Is.EqualTo(MaxPageSize), "metadata must report the size actually applied");
            Assert.That(page.TotalPages, Is.EqualTo(ExpectedTotalPages(page.TotalCount, MaxPageSize)));
        });
    }

    [Test]
    public async Task Non_positive_page_size_is_raised_to_1(
        [Values] Resource resource,
        [Values(0, -5)] int pageSize)
    {
        var page = await FetchAsync(resource, $"pageSize={pageSize}");

        ApiAssert.Status(page.Response, HttpStatusCode.OK);
        Assert.Multiple(() =>
        {
            Assert.That(page.ItemCount, Is.EqualTo(1));
            Assert.That(page.PageSize, Is.EqualTo(1), "metadata must report the size actually applied");
            Assert.That(page.TotalPages, Is.EqualTo(page.TotalCount));
        });
    }

    [Test]
    public async Task Non_positive_page_is_treated_as_first_page(
        [Values] Resource resource,
        [Values(0, -1)] int pageNumber)
    {
        var page = await FetchAsync(resource, $"page={pageNumber}&pageSize=5");

        ApiAssert.Status(page.Response, HttpStatusCode.OK);
        Assert.Multiple(() =>
        {
            Assert.That(page.ItemCount, Is.EqualTo(Math.Min(5, page.TotalCount)));
            Assert.That(page.Page, Is.EqualTo(1), "metadata must report the page actually returned");
            Assert.That(page.Rels, Does.Not.Contain("prev"));
        });
    }

    [Test]
    public async Task Page_beyond_the_last_is_empty_but_keeps_total_count([Values] Resource resource)
    {
        var page = await FetchAsync(resource, "page=100000&pageSize=5");

        ApiAssert.Status(page.Response, HttpStatusCode.OK);
        Assert.Multiple(() =>
        {
            Assert.That(page.ItemCount, Is.EqualTo(0));
            Assert.That(page.TotalCount, Is.GreaterThan(0));
            Assert.That(page.Rels, Does.Not.Contain("next"));
        });
    }

    [Test]
    public async Task Largest_possible_page_number_returns_an_empty_page([Values] Resource resource)
    {
        var page = await FetchAsync(resource, $"page={int.MaxValue}&pageSize=100");

        ApiAssert.Status(page.Response, HttpStatusCode.OK);
        Assert.That(page.ItemCount, Is.EqualTo(0));
    }

    [Test]
    public async Task Non_numeric_paging_values_return_validation_error(
        [Values] Resource resource,
        [Values("page", "pageSize")] string parameter)
    {
        var page = await FetchAsync(resource, $"{parameter}=abc");

        ApiAssert.ValidationError(page.Response, parameter);
    }

    // ── helpers ──────────────────────────────────────────────────────────────

    private static int ExpectedTotalPages(int totalCount, int pageSize) =>
        (int)Math.Ceiling((double)totalCount / pageSize);

    private static async Task<RawPage> FetchAsync(Resource resource, string? query)
    {
        var path = resource switch
        {
            Resource.Animals => "api/animals/search",
            Resource.Reports => "api/reports",
            _ => throw new ArgumentOutOfRangeException(nameof(resource)),
        };

        var viewer   = await As(UserRole.Viewer);
        var response = await ApiResponse.FromAsync(await viewer.Http.GetAsync(query is null ? path : $"{path}?{query}"));
        return new RawPage(response);
    }

    private sealed class RawPage
    {
        private readonly JsonElement _root;

        public RawPage(ApiResponse response)
        {
            Response = response;
            if (response.StatusCode == HttpStatusCode.OK)
                _root = JsonDocument.Parse(response.RawBody).RootElement;
        }

        public ApiResponse Response { get; }

        public int ItemCount  => _root.GetProperty("items").GetArrayLength();
        public int Page       => _root.GetProperty("page").GetInt32();
        public int PageSize   => _root.GetProperty("pageSize").GetInt32();
        public int TotalCount => _root.GetProperty("totalCount").GetInt32();
        public int TotalPages => _root.GetProperty("totalPages").GetInt32();

        public IReadOnlyList<string> Rels =>
            _root.GetProperty("links").EnumerateArray().Select(l => l.GetProperty("rel").GetString()!).ToList();

        public string LinkHref(string rel) =>
            _root.GetProperty("links").EnumerateArray()
                .Single(l => l.GetProperty("rel").GetString() == rel)
                .GetProperty("href").GetString()!;
    }
}
