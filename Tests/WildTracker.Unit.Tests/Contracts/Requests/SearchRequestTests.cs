using NUnit.Framework;
using WildTracker.Contracts.Requests;
using WildTracker.Domain.Enums;
using WildTracker.Domain.Queries;

namespace WildTracker.Unit.Tests.Contracts.Requests;

[TestFixture]
public class SearchRequestTests
{
    [Test]
    public void AnimalSearchRequest_ToFilter_CopiesAllCriteria()
    {
        var request = new AnimalSearchRequest
        {
            Species      = Species.Lynx,
            HealthStatus = AnimalHealthStatus.Injured,
            SearchTerm   = "lynx",
            Page         = 3,
            PageSize     = 15,
        };

        var filter = request.ToFilter();

        Assert.Multiple(() =>
        {
            Assert.That(filter.Species,      Is.EqualTo(Species.Lynx));
            Assert.That(filter.HealthStatus, Is.EqualTo(AnimalHealthStatus.Injured));
            Assert.That(filter.SearchTerm,   Is.EqualTo("lynx"));
            Assert.That(filter.Page,         Is.EqualTo(3));
            Assert.That(filter.PageSize,     Is.EqualTo(15));
        });
    }

    [Test]
    public void AnimalSearchRequest_ToFilter_NormalizesPaging()
    {
        var filter = new AnimalSearchRequest { Page = 0, PageSize = 1000 }.ToFilter();

        Assert.Multiple(() =>
        {
            Assert.That(filter.Page,     Is.EqualTo(1));
            Assert.That(filter.PageSize, Is.EqualTo(Paging.MaxPageSize));
        });
    }

    [Test]
    public void SightingReportSearchRequest_ToFilter_CopiesAllCriteria()
    {
        var animalId = Guid.NewGuid();
        var userId   = Guid.NewGuid();
        var from     = new DateTime(2025, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        var to       = new DateTime(2025, 5, 31, 0, 0, 0, DateTimeKind.Utc);
        var request  = new SightingReportSearchRequest
        {
            AnimalId         = animalId,
            AnimalSearchTerm = "wolf",
            Species          = Species.Wolf,
            ReportedByUserId = userId,
            Status           = ReportStatus.Verified,
            From             = from,
            To               = to,
            Page             = 2,
            PageSize         = 10,
        };

        var filter = request.ToFilter();

        Assert.Multiple(() =>
        {
            Assert.That(filter.AnimalId,         Is.EqualTo(animalId));
            Assert.That(filter.AnimalSearchTerm, Is.EqualTo("wolf"));
            Assert.That(filter.Species,          Is.EqualTo(Species.Wolf));
            Assert.That(filter.ReportedByUserId, Is.EqualTo(userId));
            Assert.That(filter.Status,           Is.EqualTo(ReportStatus.Verified));
            Assert.That(filter.From,             Is.EqualTo(from));
            Assert.That(filter.To,               Is.EqualTo(to));
            Assert.That(filter.Page,             Is.EqualTo(2));
            Assert.That(filter.PageSize,         Is.EqualTo(10));
        });
    }
}
