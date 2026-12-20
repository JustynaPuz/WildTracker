using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using WildTracker.Domain.Enums;
using WildTracker.Infrastructure.Persistence.Repositories;
using WildTracker.Integration.Tests.Persistence.Support;

namespace WildTracker.Integration.Tests.Persistence.Tests;

/// <summary>UpdateAsync must work for entities loaded by the same context (tracked) and for detached ones.</summary>
[TestFixture]
public class RepositoryUpdateTests : PersistenceTestBase
{
    [Test]
    public async Task Tracked_entity_changes_are_saved_without_marking_the_whole_row()
    {
        var animal = TestData.Animal("UPD-TRACKED", "Before", Species.Wolf, AnimalHealthStatus.Healthy, "keep me");
        await using (var setup = Database.CreateContext())
            await new AnimalRepository(setup).AddAsync(animal);

        await using (var context = Database.CreateContext())
        {
            var repo = new AnimalRepository(context);
            var loaded = (await repo.GetByIdAsync(animal.Id))!;
            Assert.That(context.Entry(loaded).State, Is.Not.EqualTo(EntityState.Detached), "precondition: tracked");

            loaded.UpdateDetails("After", Species.Wolf, AnimalHealthStatus.Sick, "keep me");
            await repo.UpdateAsync(loaded);
        }

        await using var read = Database.CreateContext();
        var stored = await read.Animals.AsNoTracking().SingleAsync(a => a.Id == animal.Id);
        Assert.Multiple(() =>
        {
            Assert.That(stored.Name, Is.EqualTo("After"));
            Assert.That(stored.HealthStatus, Is.EqualTo(AnimalHealthStatus.Sick));
            Assert.That(stored.Description, Is.EqualTo("keep me"));
            Assert.That(stored.UpdatedAtUtc, Is.Not.Null);
        });
    }

    [Test]
    public async Task Detached_entity_is_attached_and_saved()
    {
        var animal = TestData.Animal("UPD-DETACHED", "Before");
        await using (var setup = Database.CreateContext())
            await new AnimalRepository(setup).AddAsync(animal);

        WildTracker.Domain.Entities.Animal detached;
        await using (var first = Database.CreateContext())
            detached = await first.Animals.AsNoTracking().SingleAsync(a => a.Id == animal.Id);

        detached.UpdateDetails("After", Species.Bear, AnimalHealthStatus.Injured, "new");
        await using (var second = Database.CreateContext())
        {
            Assert.That(second.Entry(detached).State, Is.EqualTo(EntityState.Detached), "precondition: detached");
            await new AnimalRepository(second).UpdateAsync(detached);
        }

        await using var read = Database.CreateContext();
        var stored = await read.Animals.AsNoTracking().SingleAsync(a => a.Id == animal.Id);
        Assert.Multiple(() =>
        {
            Assert.That(stored.Name, Is.EqualTo("After"));
            Assert.That(stored.Species, Is.EqualTo(Species.Bear));
            Assert.That(stored.HealthStatus, Is.EqualTo(AnimalHealthStatus.Injured));
            Assert.That(stored.Description, Is.EqualTo("new"));
        });
    }

    [Test]
    public async Task Update_without_changes_does_not_alter_the_row()
    {
        var animal = TestData.Animal("UPD-NOOP");
        await using (var setup = Database.CreateContext())
            await new AnimalRepository(setup).AddAsync(animal);

        await using (var context = Database.CreateContext())
        {
            var repo = new AnimalRepository(context);
            await repo.UpdateAsync((await repo.GetByIdAsync(animal.Id))!);
        }

        await using var read = Database.CreateContext();
        var stored = await read.Animals.AsNoTracking().SingleAsync(a => a.Id == animal.Id);
        Assert.That(stored.UpdatedAtUtc, Is.Null);
    }
}
