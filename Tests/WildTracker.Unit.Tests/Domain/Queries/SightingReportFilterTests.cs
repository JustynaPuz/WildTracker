using NUnit.Framework;
using WildTracker.Domain.Queries;

namespace WildTracker.Unit.Tests.Domain.Queries;

[TestFixture]
public class SightingReportFilterTests
{
    [Test]
    public void DateRange_WithUnspecifiedKind_IsTreatedAsUtc()
    {
        var from = new DateTime(2025, 5, 1, 0, 0, 0, DateTimeKind.Unspecified);
        var to   = new DateTime(2025, 5, 31, 18, 0, 0, DateTimeKind.Unspecified);

        var filter = new SightingReportFilter { From = from, To = to };

        Assert.Multiple(() =>
        {
            Assert.That(filter.From!.Value.Kind,  Is.EqualTo(DateTimeKind.Utc));
            Assert.That(filter.From!.Value.Ticks, Is.EqualTo(from.Ticks));
            Assert.That(filter.To!.Value.Kind,    Is.EqualTo(DateTimeKind.Utc));
            Assert.That(filter.To!.Value.Ticks,   Is.EqualTo(to.Ticks));
        });
    }

    [Test]
    public void DateRange_WithLocalKind_IsConvertedToUtc()
    {
        var from = new DateTime(2025, 5, 1, 12, 0, 0, DateTimeKind.Local);

        var filter = new SightingReportFilter { From = from };

        Assert.That(filter.From, Is.EqualTo(from.ToUniversalTime()));
    }

    [Test]
    public void DateRange_WithUtcKind_IsKeptUnchanged()
    {
        var from = new DateTime(2025, 5, 1, 12, 0, 0, DateTimeKind.Utc);

        var filter = new SightingReportFilter { From = from };

        Assert.That(filter.From, Is.EqualTo(from));
    }

    [Test]
    public void DateRange_WhenNotSet_IsNull()
    {
        var filter = new SightingReportFilter();

        Assert.Multiple(() =>
        {
            Assert.That(filter.From, Is.Null);
            Assert.That(filter.To,   Is.Null);
        });
    }

    [Test]
    public void DateOnlyTo_CoversTheWholeDay()
    {
        var filter = new SightingReportFilter { To = new DateTime(2025, 5, 31, 0, 0, 0, DateTimeKind.Unspecified) };

        Assert.That(filter.To, Is.EqualTo(new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc).AddTicks(-10)));
    }

    [Test]
    public void UtcMidnightTo_IsKeptUnchanged()
    {
        var to = new DateTime(2025, 5, 31, 0, 0, 0, DateTimeKind.Utc);

        var filter = new SightingReportFilter { To = to };

        Assert.That(filter.To, Is.EqualTo(to));
    }
}
