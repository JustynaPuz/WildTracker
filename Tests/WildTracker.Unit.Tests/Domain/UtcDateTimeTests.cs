using NUnit.Framework;
using WildTracker.Domain.Common;

namespace WildTracker.Unit.Tests.Domain;

[TestFixture]
public class UtcDateTimeTests
{
    private static readonly DateTime Moment = new(2025, 6, 1, 12, 30, 45, 123);

    [Test]
    public void Utc_value_is_returned_unchanged()
    {
        var utc = DateTime.SpecifyKind(Moment, DateTimeKind.Utc);

        var result = UtcDateTime.Normalize(utc);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.EqualTo(utc));
            Assert.That(result.Kind, Is.EqualTo(DateTimeKind.Utc));
        });
    }

    [Test]
    public void Unspecified_value_is_taken_as_utc_without_shifting_the_clock_time()
    {
        var unspecified = DateTime.SpecifyKind(Moment, DateTimeKind.Unspecified);

        var result = UtcDateTime.Normalize(unspecified);

        Assert.Multiple(() =>
        {
            Assert.That(result.Kind, Is.EqualTo(DateTimeKind.Utc));
            Assert.That(result.Ticks, Is.EqualTo(Moment.Ticks));
        });
    }

    [Test]
    public void Local_value_is_converted_to_the_same_instant_in_utc()
    {
        var local = DateTime.SpecifyKind(Moment, DateTimeKind.Local);

        var result = UtcDateTime.Normalize(local);

        Assert.Multiple(() =>
        {
            Assert.That(result.Kind, Is.EqualTo(DateTimeKind.Utc));
            Assert.That(result, Is.EqualTo(local.ToUniversalTime()));
        });
    }

    [Test]
    public void Normalizing_twice_changes_nothing()
    {
        var once = UtcDateTime.Normalize(DateTime.SpecifyKind(Moment, DateTimeKind.Local));

        Assert.That(UtcDateTime.Normalize(once), Is.EqualTo(once));
    }
}
