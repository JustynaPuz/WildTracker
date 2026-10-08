using System.Net;
using NUnit.Framework;
using WildTracker.Contracts.Requests;
using WildTracker.Domain.Enums;
using WildTracker.Integration.Tests.API.Assertions;
using WildTracker.Integration.Tests.API.Builders;

namespace WildTracker.Integration.Tests.API.Tests.Reports;

/// <summary>Role matrix for /api/reports. null role = anonymous caller.</summary>
[TestFixture]
public class ReportsRbacTests : ApiTestBase
{
    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.OK)]
    [TestCase(UserRole.Ranger, HttpStatusCode.OK)]
    [TestCase(UserRole.Admin,  HttpStatusCode.OK)]
    public async Task Search(UserRole? role, HttpStatusCode expected)
    {
        var client = await As(role);

        var response = await client.Reports.SearchAsync(new SightingReportSearchRequest());

        ApiAssert.Status(response, expected);
    }

    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.OK)]
    [TestCase(UserRole.Ranger, HttpStatusCode.OK)]
    [TestCase(UserRole.Admin,  HttpStatusCode.OK)]
    public async Task Get(UserRole? role, HttpStatusCode expected)
    {
        var report = await Given.ReportAsync();
        var client = await As(role);

        var response = await client.Reports.GetAsync(report.Id);

        ApiAssert.Status(response, expected);
    }

    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Ranger, HttpStatusCode.Created)]
    [TestCase(UserRole.Admin,  HttpStatusCode.Created)]
    public async Task Create(UserRole? role, HttpStatusCode expected)
    {
        var animal = await Given.AnimalAsync();
        var client = await As(role);

        var response = await client.Reports.CreateAsync(new CreateSightingReportRequestBuilder().ForAnimal(animal.Id).Build());

        ApiAssert.Status(response, expected);
    }

    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Ranger, HttpStatusCode.OK)]
    [TestCase(UserRole.Admin,  HttpStatusCode.OK)]
    public async Task Approve(UserRole? role, HttpStatusCode expected)
    {
        var report = await Given.ReportAsync(ReportStatus.Pending);
        var client = await As(role);

        var response = await client.Reports.ApproveAsync(report.Id);

        ApiAssert.Status(response, expected);
    }

    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Ranger, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Admin,  HttpStatusCode.NoContent)]
    public async Task Delete(UserRole? role, HttpStatusCode expected)
    {
        var report = await Given.ReportAsync();
        var client = await As(role);

        var response = await client.Reports.DeleteAsync(report.Id);

        ApiAssert.Status(response, expected);
    }

    [Test]
    public async Task Forbidden_delete_leaves_report_in_place()
    {
        var report = await Given.ReportAsync();
        var ranger = await As(UserRole.Ranger);

        await ranger.Reports.DeleteAsync(report.Id);

        ApiAssert.Status(await ranger.Reports.GetAsync(report.Id), HttpStatusCode.OK);
    }
}
