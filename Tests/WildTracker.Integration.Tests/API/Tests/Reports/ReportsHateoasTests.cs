using NUnit.Framework;
using WildTracker.Domain.Enums;
using WildTracker.Integration.Tests.API.Assertions;

namespace WildTracker.Integration.Tests.API.Tests.Reports;

/// <summary>The links on a report advertise only the transitions that are valid for its current status.</summary>
[TestFixture]
public class ReportsHateoasTests : ApiTestBase
{
    private static readonly string[] AlwaysPresent = ["self", "delete", "animal", "notes"];

    private static IEnumerable<TestCaseData> LinksByStatus()
    {
        yield return new TestCaseData(ReportStatus.Pending,  ReportType.Sighting, new[] { "update", "approve", "reject" });
        yield return new TestCaseData(ReportStatus.Verified, ReportType.Injury,   new[] { "resolve" });
        yield return new TestCaseData(ReportStatus.Verified, ReportType.Sighting, Array.Empty<string>());
        yield return new TestCaseData(ReportStatus.Rejected, ReportType.Sighting, Array.Empty<string>());
        yield return new TestCaseData(ReportStatus.Resolved, ReportType.Injury,   Array.Empty<string>());
    }

    // a verified report offers "resolve" only when its type requires action
    [TestCaseSource(nameof(LinksByStatus))]
    public async Task Report_exposes_transition_links_matching_its_status(ReportStatus status, ReportType type, string[] transitionRels)
    {
        var report = await Given.ReportAsync(status, b => b.WithReportType(type));
        var viewer = await As(UserRole.Viewer);

        var fetched = (await viewer.Reports.GetAsync(report.Id)).Body;

        ApiAssert.HasExactlyLinks(fetched.Links, [.. AlwaysPresent, .. transitionRels]);
    }

    [Test]
    public async Task Self_link_points_at_the_report()
    {
        var report = await Given.ReportAsync();
        var viewer = await As(UserRole.Viewer);

        var self = report.Links.Single(l => l.Rel == "self");
        var response = await viewer.Http.GetAsync(self.Href);

        Assert.That(self.Method, Is.EqualTo("GET"));
        Assert.That(response.IsSuccessStatusCode, Is.True, $"GET {self.Href} returned {(int)response.StatusCode}");
    }
}
