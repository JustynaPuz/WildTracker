using NUnit.Framework;
using WildTracker.Contracts.DTOs;
using WildTracker.Contracts.Requests;
using WildTracker.Domain.Enums;
using WildTracker.Integration.Tests.API.Builders;

namespace WildTracker.Integration.Tests.API.Tests.Animals;

/// <summary>
/// Every test puts a unique token in the names of its own animals and searches by it,
/// so seeded data and other tests running in parallel never leak into the results.
/// </summary>
[TestFixture]
public class AnimalsSearchTests : ApiTestBase
{
    [Test]
    public async Task SearchTerm_matches_name_case_insensitively()
    {
        var token   = Unique.Suffix();
        var matched = await Given.AnimalAsync(a => a.WithName($"Wolf {token}"));
        await Given.AnimalAsync(a => a.WithName($"Wolf {Unique.Suffix()}"));

        var result = await SearchAsync(new AnimalSearchRequest { SearchTerm = token.ToLowerInvariant() });

        Assert.That(result.Items.Select(a => a.Id), Is.EqualTo(new[] { matched.Id }));
        Assert.That(result.TotalCount, Is.EqualTo(1));
    }

    [Test]
    public async Task SearchTerm_matches_identifier()
    {
        var identifier = Unique.AnimalIdentifier("SRCH");
        var matched    = await Given.AnimalAsync(a => a.WithIdentifier(identifier));

        var result = await SearchAsync(new AnimalSearchRequest { SearchTerm = identifier });

        Assert.That(result.Items.Select(a => a.Id), Is.EqualTo(new[] { matched.Id }));
    }

    [Test]
    public async Task Species_filter_returns_only_that_species()
    {
        var token = Unique.Suffix();
        var bear  = await Given.AnimalAsync(a => a.WithName($"Bear {token}").WithSpecies(Species.Bear));
        await Given.AnimalAsync(a => a.WithName($"Wolf {token}").WithSpecies(Species.Wolf));

        var result = await SearchAsync(new AnimalSearchRequest { SearchTerm = token, Species = Species.Bear });

        Assert.That(result.Items.Select(a => a.Id), Is.EqualTo(new[] { bear.Id }));
    }

    [Test]
    public async Task HealthStatus_filter_returns_only_that_status()
    {
        var token   = Unique.Suffix();
        var injured = await Given.AnimalAsync(a => a.WithName($"Lynx {token}").WithHealthStatus(AnimalHealthStatus.Injured));
        await Given.AnimalAsync(a => a.WithName($"Lynx {token} healthy").WithHealthStatus(AnimalHealthStatus.Healthy));

        var result = await SearchAsync(new AnimalSearchRequest { SearchTerm = token, HealthStatus = AnimalHealthStatus.Injured });

        Assert.That(result.Items.Select(a => a.Id), Is.EqualTo(new[] { injured.Id }));
    }

    [Test]
    public async Task Filters_are_combined_with_AND()
    {
        var token = Unique.Suffix();
        var match = await Given.AnimalAsync(a => a.WithName($"A {token}").WithSpecies(Species.Deer).WithHealthStatus(AnimalHealthStatus.Sick));
        await Given.AnimalAsync(a => a.WithName($"B {token}").WithSpecies(Species.Deer).WithHealthStatus(AnimalHealthStatus.Healthy));
        await Given.AnimalAsync(a => a.WithName($"C {token}").WithSpecies(Species.Boar).WithHealthStatus(AnimalHealthStatus.Sick));

        var result = await SearchAsync(new AnimalSearchRequest
        {
            SearchTerm   = token,
            Species      = Species.Deer,
            HealthStatus = AnimalHealthStatus.Sick,
        });

        Assert.That(result.Items.Select(a => a.Id), Is.EqualTo(new[] { match.Id }));
    }

    [Test]
    public async Task No_match_returns_empty_page()
    {
        var result = await SearchAsync(new AnimalSearchRequest { SearchTerm = $"nothing-{Unique.Suffix()}" });

        Assert.Multiple(() =>
        {
            Assert.That(result.Items, Is.Empty);
            Assert.That(result.TotalCount, Is.EqualTo(0));
        });
    }

    [Test]
    public async Task Results_are_paged_and_ordered_by_name()
    {
        var token = Unique.Suffix();
        var c = await Given.AnimalAsync(a => a.WithName($"{token} C"));
        var a = await Given.AnimalAsync(x => x.WithName($"{token} A"));
        var b = await Given.AnimalAsync(x => x.WithName($"{token} B"));

        var page1 = await SearchAsync(new AnimalSearchRequest { SearchTerm = token, Page = 1, PageSize = 2 });
        var page2 = await SearchAsync(new AnimalSearchRequest { SearchTerm = token, Page = 2, PageSize = 2 });

        Assert.Multiple(() =>
        {
            Assert.That(page1.Items.Select(x => x.Id), Is.EqualTo(new[] { a.Id, b.Id }));
            Assert.That(page2.Items.Select(x => x.Id), Is.EqualTo(new[] { c.Id }));
            Assert.That(page1.TotalCount, Is.EqualTo(3));
            Assert.That(page1.TotalPages, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Pagination_links_point_to_neighbouring_pages()
    {
        var token = Unique.Suffix();
        for (var i = 0; i < 3; i++)
            await Given.AnimalAsync(a => a.WithName($"{token} {i}"));

        var first = await SearchAsync(new AnimalSearchRequest { SearchTerm = token, Page = 1, PageSize = 1 });
        var mid   = await SearchAsync(new AnimalSearchRequest { SearchTerm = token, Page = 2, PageSize = 1 });
        var last  = await SearchAsync(new AnimalSearchRequest { SearchTerm = token, Page = 3, PageSize = 1 });

        Assert.Multiple(() =>
        {
            Assert.That(Rels(first), Does.Contain("next").And.Not.Contain("prev"));
            Assert.That(Rels(mid),   Does.Contain("next").And.Contain("prev"));
            Assert.That(Rels(last),  Does.Contain("prev").And.Not.Contain("next"));
            Assert.That(mid.Links.Single(l => l.Rel == "next").Href, Does.Contain("page=3"));
        });
    }

    private static IEnumerable<string> Rels(Contracts.Common.PagedResult<AnimalDto> page) =>
        page.Links.Select(l => l.Rel);

    private async Task<Contracts.Common.PagedResult<AnimalDto>> SearchAsync(AnimalSearchRequest request)
    {
        var viewer = await As(UserRole.Viewer);
        return (await viewer.Animals.SearchAsync(request)).Body;
    }
}
