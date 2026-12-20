using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using WildTracker.Domain.Entities;
using WildTracker.Infrastructure.Persistence;

namespace WildTracker.Integration.Tests.Persistence.Tests;

/// <summary>
/// The column limits of the EF model must equal the limits the validators and the domain enforce,
/// otherwise a value that passes validation could still fail (or be cut) in the database.
/// The model is built without opening a connection.
/// </summary>
[TestFixture]
public class SchemaLimitsTests
{
    private static AppDbContext Model() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql("Host=localhost;Database=model_only").Options);

    [TestCase(typeof(Animal),          "Identifier",  50)]
    [TestCase(typeof(Animal),          "Name",        100)]
    [TestCase(typeof(Animal),          "Description", 1000)]
    [TestCase(typeof(AppUser),         "FirstName",   100)]
    [TestCase(typeof(AppUser),         "LastName",    100)]
    [TestCase(typeof(AppUser),         "Email",       200)]
    [TestCase(typeof(ObservationNote), "Content",     1000)]
    [TestCase(typeof(SightingReport),  "Description", 2000)]
    public void Column_length_matches_the_validation_limit(Type entity, string property, int expected)
    {
        using var context = Model();

        var actual = context.Model.FindEntityType(entity)!.FindProperty(property)!.GetMaxLength();

        Assert.That(actual, Is.EqualTo(expected), $"{entity.Name}.{property}");
    }

    [Test]
    public void Location_columns_match_the_validation_limit()
    {
        using var context = Model();
        var location = context.Model.FindEntityType(typeof(SightingReport))!
            .GetNavigations().Single(n => n.Name == "Location").TargetEntityType;

        Assert.Multiple(() =>
        {
            Assert.That(location.FindProperty("Region")!.GetMaxLength(), Is.EqualTo(100));
            Assert.That(location.FindProperty("ForestDistrict")!.GetMaxLength(), Is.EqualTo(100));
        });
    }
}
