using NUnit.Framework;
using WildTracker.Domain.Queries;

namespace WildTracker.Unit.Tests.Domain.Queries;

[TestFixture]
public class PagingTests
{
    [TestCase(1,    1)]
    [TestCase(5,    5)]
    [TestCase(0,    1)]
    [TestCase(-3,   1)]
    [TestCase(int.MaxValue, int.MaxValue / Paging.MaxPageSize)]
    public void Filters_normalize_page(int requested, int expected)
    {
        Assert.Multiple(() =>
        {
            Assert.That(new AnimalFilter { Page = requested }.Page, Is.EqualTo(expected));
            Assert.That(new SightingReportFilter { Page = requested }.Page, Is.EqualTo(expected));
        });
    }

    [TestCase(20,   20)]
    [TestCase(100,  100)]
    [TestCase(101,  100)]
    [TestCase(1000, 100)]
    [TestCase(0,    1)]
    [TestCase(-5,   1)]
    public void Filters_normalize_page_size(int requested, int expected)
    {
        Assert.Multiple(() =>
        {
            Assert.That(new AnimalFilter { PageSize = requested }.PageSize, Is.EqualTo(expected));
            Assert.That(new SightingReportFilter { PageSize = requested }.PageSize, Is.EqualTo(expected));
        });
    }

    [Test]
    public void Filters_default_to_first_page_of_20()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new AnimalFilter().Page, Is.EqualTo(1));
            Assert.That(new AnimalFilter().PageSize, Is.EqualTo(Paging.DefaultPageSize));
            Assert.That(new SightingReportFilter().Page, Is.EqualTo(1));
            Assert.That(new SightingReportFilter().PageSize, Is.EqualTo(Paging.DefaultPageSize));
        });
    }
}
