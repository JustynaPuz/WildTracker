using System.Net;
using NUnit.Framework;
using WildTracker.Contracts.DTOs;
using WildTracker.Domain.Enums;
using WildTracker.Integration.Tests.API.Assertions;
using WildTracker.Integration.Tests.API.Clients;

namespace WildTracker.Integration.Tests.API.Tests.Reports;

/// <summary>
/// Pending ─approve→ Verified ─resolve→ Resolved
/// Pending ─reject─→ Rejected
/// Every other transition must return 409 and leave the status unchanged.
/// </summary>
[TestFixture]
public class ReportStatusTransitionTests : ApiTestBase
{
    public enum Transition { Approve, Reject, Resolve }

    [TestCase(ReportStatus.Pending,  Transition.Approve, ReportStatus.Verified)]
    [TestCase(ReportStatus.Pending,  Transition.Reject,  ReportStatus.Rejected)]
    [TestCase(ReportStatus.Verified, Transition.Resolve, ReportStatus.Resolved)]
    public async Task Allowed_transition_changes_status(ReportStatus from, Transition transition, ReportStatus to)
    {
        var report = await Given.ReportAsync(from);
        var ranger = await As(UserRole.Ranger);

        var response = await Apply(ranger, transition, report.Id);

        ApiAssert.Status(response, HttpStatusCode.OK);
        Assert.That(response.Body.Status, Is.EqualTo(to));
        Assert.That((await ranger.Reports.GetAsync(report.Id)).Body.Status, Is.EqualTo(to), "status was not persisted");
    }

    [TestCase(ReportStatus.Pending,  Transition.Resolve)]
    [TestCase(ReportStatus.Verified, Transition.Approve)]
    [TestCase(ReportStatus.Verified, Transition.Reject)]
    [TestCase(ReportStatus.Rejected, Transition.Approve)]
    [TestCase(ReportStatus.Rejected, Transition.Reject)]
    [TestCase(ReportStatus.Rejected, Transition.Resolve)]
    [TestCase(ReportStatus.Resolved, Transition.Approve)]
    [TestCase(ReportStatus.Resolved, Transition.Reject)]
    [TestCase(ReportStatus.Resolved, Transition.Resolve)]
    public async Task Disallowed_transition_returns_409_and_keeps_status(ReportStatus from, Transition transition)
    {
        var report = await Given.ReportAsync(from);
        var ranger = await As(UserRole.Ranger);

        var response = await Apply(ranger, transition, report.Id);

        ApiAssert.Problem(response, HttpStatusCode.Conflict);
        Assert.That((await ranger.Reports.GetAsync(report.Id)).Body.Status, Is.EqualTo(from));
    }

    [TestCase(Transition.Approve)]
    [TestCase(Transition.Reject)]
    [TestCase(Transition.Resolve)]
    public async Task Transition_on_unknown_report_returns_404(Transition transition)
    {
        var ranger = await As(UserRole.Ranger);

        var response = await Apply(ranger, transition, Guid.NewGuid());

        ApiAssert.Problem(response, HttpStatusCode.NotFound);
    }

    private static Task<ApiResponse<SightingReportDto>> Apply(WildTrackerApiClient client, Transition transition, Guid id) =>
        transition switch
        {
            Transition.Approve => client.Reports.ApproveAsync(id),
            Transition.Reject  => client.Reports.RejectAsync(id),
            Transition.Resolve => client.Reports.ResolveAsync(id),
            _ => throw new ArgumentOutOfRangeException(nameof(transition)),
        };
}
