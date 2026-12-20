using System.Globalization;
using System.Net;
using NUnit.Framework;
using WildTracker.Contracts.Common;
using WildTracker.Contracts.DTOs;
using WildTracker.Contracts.Requests;
using WildTracker.Domain.Enums;
using WildTracker.Integration.Tests.API.Assertions;
using WildTracker.Integration.Tests.API.Builders;
using WildTracker.Integration.Tests.API.Clients;

namespace WildTracker.Integration.Tests.API.Tests.Reports;

/// <summary>
/// Each test scopes its search to animals it created (animalId or a unique name token),
/// so seeded reports and parallel tests never show up in the results.
/// </summary>
[TestFixture]
public class ReportsSearchTests : ApiTestBase
{
    // Whole seconds at midday: no clash with Postgres microsecond precision or "not in the future" validation
    private static readonly DateTime Today = DateTime.UtcNow.Date.AddHours(12).AddDays(-1);

    [Test]
    public async Task AnimalId_filter_returns_only_reports_of_that_animal()
    {
        var animal = await Given.AnimalAsync();
        var r1     = await Given.ReportAsync(configure: r => r.ForAnimal(animal.Id));
        var r2     = await Given.ReportAsync(configure: r => r.ForAnimal(animal.Id));
        await Given.ReportAsync();

        var result = await SearchAsync(new SightingReportSearchRequest { AnimalId = animal.Id });

        Assert.That(Ids(result), Is.EquivalentTo(new[] { r1.Id, r2.Id }));
        Assert.That(result.TotalCount, Is.EqualTo(2));
    }

    [Test]
    public async Task AnimalSearchTerm_matches_animal_name_case_insensitively()
    {
        var token  = Unique.Suffix();
        var animal = await Given.AnimalAsync(a => a.WithName($"Wolf {token}"));
        var report = await Given.ReportAsync(configure: r => r.ForAnimal(animal.Id));

        var result = await SearchAsync(new SightingReportSearchRequest { AnimalSearchTerm = token.ToLowerInvariant() });

        Assert.That(Ids(result), Is.EqualTo(new[] { report.Id }));
    }

    [Test]
    public async Task AnimalSearchTerm_matches_animal_identifier()
    {
        var identifier = Unique.AnimalIdentifier("RPT");
        var animal     = await Given.AnimalAsync(a => a.WithIdentifier(identifier));
        var report     = await Given.ReportAsync(configure: r => r.ForAnimal(animal.Id));

        var result = await SearchAsync(new SightingReportSearchRequest { AnimalSearchTerm = identifier });

        Assert.That(Ids(result), Is.EqualTo(new[] { report.Id }));
    }

    [Test]
    public async Task Species_filter_uses_species_of_the_animal()
    {
        var token      = Unique.Suffix();
        var bear       = await Given.AnimalAsync(a => a.WithName($"Bear {token}").WithSpecies(Species.Bear));
        var wolf       = await Given.AnimalAsync(a => a.WithName($"Wolf {token}").WithSpecies(Species.Wolf));
        var bearReport = await Given.ReportAsync(configure: r => r.ForAnimal(bear.Id));
        await Given.ReportAsync(configure: r => r.ForAnimal(wolf.Id));

        var result = await SearchAsync(new SightingReportSearchRequest { AnimalSearchTerm = token, Species = Species.Bear });

        Assert.That(Ids(result), Is.EqualTo(new[] { bearReport.Id }));
    }

    [Test]
    public async Task Status_filter_returns_only_that_status()
    {
        var animal   = await Given.AnimalAsync();
        var verified = await Given.ReportAsync(ReportStatus.Verified, r => r.ForAnimal(animal.Id));
        await Given.ReportAsync(ReportStatus.Pending,  r => r.ForAnimal(animal.Id));
        await Given.ReportAsync(ReportStatus.Rejected, r => r.ForAnimal(animal.Id));

        var result = await SearchAsync(new SightingReportSearchRequest { AnimalId = animal.Id, Status = ReportStatus.Verified });

        Assert.That(Ids(result), Is.EqualTo(new[] { verified.Id }));
    }

    [Test]
    public async Task Combined_filters_are_applied_together_as_AND()
    {
        var animal = await Given.AnimalAsync();
        var ranger = await As(UserRole.Ranger);
        var rangerId = (await SessionOf(UserRole.Ranger)).User.Id;
        var from = Today.AddDays(-1);
        var to   = Today.AddDays(1);

        // the target matches every filter; each other report differs from it in exactly one dimension
        var target = (await ranger.Reports.CreateAsync(
            new CreateSightingReportRequestBuilder().ForAnimal(animal.Id).ObservedAt(Today).Build())).Body;
        _ = (await ranger.Reports.ApproveAsync(target.Id)).Body;

        _ = (await ranger.Reports.CreateAsync(
            new CreateSightingReportRequestBuilder().ForAnimal(animal.Id).ObservedAt(Today).Build())).Body; // still Pending
        _ = await Given.ReportAsync(ReportStatus.Verified,
            r => r.ForAnimal(animal.Id).ObservedAt(Today));                                               // created by Admin
        var otherDate = (await ranger.Reports.CreateAsync(
            new CreateSightingReportRequestBuilder().ForAnimal(animal.Id).ObservedAt(Today.AddDays(-10)).Build())).Body;
        _ = (await ranger.Reports.ApproveAsync(otherDate.Id)).Body;

        var result = await SearchAsync(new SightingReportSearchRequest
        {
            AnimalId = animal.Id, Status = ReportStatus.Verified, ReportedByUserId = rangerId, From = from, To = to,
        });

        Assert.That(Ids(result), Is.EqualTo(new[] { target.Id }));
    }

    [Test]
    public async Task ReportedByUserId_filter_returns_only_that_authors_reports()
    {
        var animal   = await Given.AnimalAsync();
        var ranger   = await As(UserRole.Ranger);
        var rangerId = (await SessionOf(UserRole.Ranger)).User.Id;
        var own      = (await ranger.Reports.CreateAsync(new CreateSightingReportRequestBuilder().ForAnimal(animal.Id).Build())).Body;
        await Given.ReportAsync(configure: r => r.ForAnimal(animal.Id)); // created by Admin

        var result = await SearchAsync(new SightingReportSearchRequest { AnimalId = animal.Id, ReportedByUserId = rangerId });

        Assert.That(Ids(result), Is.EqualTo(new[] { own.Id }));
    }

    [Test]
    public async Task Date_range_is_inclusive_on_both_ends()
    {
        var animal = await Given.AnimalAsync();
        var before = await ReportObservedAt(animal.Id, Today.AddDays(-10));
        var from   = await ReportObservedAt(animal.Id, Today.AddDays(-7));
        var inside = await ReportObservedAt(animal.Id, Today.AddDays(-5));
        var to     = await ReportObservedAt(animal.Id, Today.AddDays(-3));
        var after  = await ReportObservedAt(animal.Id, Today.AddDays(-1));

        var result = await SearchAsync(new SightingReportSearchRequest
        {
            AnimalId = animal.Id,
            From     = Today.AddDays(-7),
            To       = Today.AddDays(-3),
        });

        Assert.That(Ids(result), Is.EquivalentTo(new[] { from.Id, inside.Id, to.Id }));
        Assert.That(Ids(result), Does.Not.Contain(before.Id).And.Not.Contain(after.Id));
    }

    [Test]
    public async Task Date_without_time_as_upper_bound_includes_that_whole_day()
    {
        var animal = await Given.AnimalAsync();
        var report = await ReportObservedAt(animal.Id, Today);
        var day    = Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var viewer = await As(UserRole.Viewer);

        var response = await ApiResponse<PagedResult<SightingReportDto>>.FromAsync(
            await viewer.Http.GetAsync($"api/reports?animalId={animal.Id}&from={day}&to={day}"));

        Assert.That(Ids(response.Body), Is.EqualTo(new[] { report.Id }));
    }

    [Test]
    public async Task Results_are_ordered_newest_observation_first_and_paged()
    {
        var animal = await Given.AnimalAsync();
        var oldest = await ReportObservedAt(animal.Id, Today.AddDays(-3));
        var newest = await ReportObservedAt(animal.Id, Today.AddDays(-1));
        var middle = await ReportObservedAt(animal.Id, Today.AddDays(-2));

        var page1 = await SearchAsync(new SightingReportSearchRequest { AnimalId = animal.Id, Page = 1, PageSize = 2 });
        var page2 = await SearchAsync(new SightingReportSearchRequest { AnimalId = animal.Id, Page = 2, PageSize = 2 });

        Assert.Multiple(() =>
        {
            Assert.That(Ids(page1), Is.EqualTo(new[] { newest.Id, middle.Id }));
            Assert.That(Ids(page2), Is.EqualTo(new[] { oldest.Id }));
            Assert.That(page1.TotalCount, Is.EqualTo(3));
            Assert.That(page1.TotalPages, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Pagination_links_keep_the_active_filters()
    {
        var animal = await Given.AnimalAsync();
        await Given.ReportAsync(configure: r => r.ForAnimal(animal.Id));
        await Given.ReportAsync(configure: r => r.ForAnimal(animal.Id));

        var page1 = await SearchAsync(new SightingReportSearchRequest
        {
            AnimalId = animal.Id,
            Status   = ReportStatus.Pending,
            PageSize = 1,
        });

        var next = page1.Links.Single(l => l.Rel == "next").Href;
        Assert.That(next, Does.Contain($"animalId={animal.Id}").And.Contain("status=Pending").And.Contain("page=2"));
        Assert.That(page1.Links.Select(l => l.Rel), Does.Not.Contain("prev"));
    }

    private static IEnumerable<Guid> Ids(PagedResult<SightingReportDto> page) => page.Items.Select(r => r.Id);

    private static Task<SightingReportDto> ReportObservedAt(Guid animalId, DateTime observedAtUtc) =>
        Given.ReportAsync(configure: r => r.ForAnimal(animalId).ObservedAt(observedAtUtc));

    private async Task<PagedResult<SightingReportDto>> SearchAsync(SightingReportSearchRequest request)
    {
        var viewer = await As(UserRole.Viewer);
        return (await viewer.Reports.SearchAsync(request)).Body;
    }

    [Test]
    public async Task Date_filter_without_offset_is_accepted()
    {
        var animal = await Given.AnimalAsync();
        var inside = await ReportObservedAt(animal.Id, Today.AddDays(-2));
        var viewer = await As(UserRole.Viewer);
        var from   = Today.AddDays(-3).ToString("yyyy-MM-dd");

        var response = await ApiResponse<PagedResult<SightingReportDto>>.FromAsync(
            await viewer.Http.GetAsync($"api/reports?animalId={animal.Id}&from={from}"));

        ApiAssert.Status(response, HttpStatusCode.OK);
        Assert.That(Ids(response.Body), Is.EqualTo(new[] { inside.Id }));
    }
}
