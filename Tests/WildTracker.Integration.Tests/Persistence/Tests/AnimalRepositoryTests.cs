using Microsoft.EntityFrameworkCore;
using Npgsql;
using NUnit.Framework;
using WildTracker.Domain.Enums;
using WildTracker.Domain.Queries;
using WildTracker.Infrastructure.Persistence.Repositories;
using WildTracker.Integration.Tests.Persistence.Support;

namespace WildTracker.Integration.Tests.Persistence.Tests;

[TestFixture]
public class AnimalRepositoryTests : PersistenceTestBase
{
    [Test]
    public async Task Add_then_GetById_returns_all_fields_from_the_database()
    {
        var animal = TestData.Animal("LYNX-T-001", "Tatra Lynx", Species.Lynx, AnimalHealthStatus.Injured, "Collar #L1");
        await using (var context = Database.CreateContext())
            await new AnimalRepository(context).AddAsync(animal);

        await using var read = Database.CreateContext();
        var loaded = await new AnimalRepository(read).GetByIdAsync(animal.Id);

        Assert.That(loaded, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(loaded!.Identifier, Is.EqualTo("LYNX-T-001"));
            Assert.That(loaded.Name, Is.EqualTo("Tatra Lynx"));
            Assert.That(loaded.Species, Is.EqualTo(Species.Lynx));
            Assert.That(loaded.HealthStatus, Is.EqualTo(AnimalHealthStatus.Injured));
            Assert.That(loaded.Description, Is.EqualTo("Collar #L1"));
            Assert.That(loaded.CreatedAtUtc, Is.EqualTo(animal.CreatedAtUtc).Within(TimeSpan.FromMilliseconds(1)));
        });
    }

    [Test]
    public async Task Enums_are_stored_as_text_columns()
    {
        var animal = TestData.Animal(species: Species.Bear, health: AnimalHealthStatus.Sick);
        await using (var context = Database.CreateContext())
            await new AnimalRepository(context).AddAsync(animal);

        var species = await Database.ScalarAsync<string>(
            "SELECT \"Species\" FROM \"Animals\" WHERE \"Id\" = @id", ("id", animal.Id));
        var health = await Database.ScalarAsync<string>(
            "SELECT \"HealthStatus\" FROM \"Animals\" WHERE \"Id\" = @id", ("id", animal.Id));

        Assert.Multiple(() =>
        {
            Assert.That(species, Is.EqualTo("Bear"));
            Assert.That(health, Is.EqualTo("Sick"));
        });
    }

    [Test]
    public async Task Duplicate_identifier_is_rejected_by_the_unique_index()
    {
        await using (var context = Database.CreateContext())
            await new AnimalRepository(context).AddAsync(TestData.Animal("DEER-T-001", "First"));

        await using var second = Database.CreateContext();
        var ex = Assert.ThrowsAsync<DbUpdateException>(
            () => new AnimalRepository(second).AddAsync(TestData.Animal("DEER-T-001", "Second")));

        Assert.That(ex!.InnerException, Is.InstanceOf<PostgresException>());
        Assert.That(((PostgresException)ex.InnerException!).SqlState, Is.EqualTo(PostgresErrorCodes.UniqueViolation));
    }

    [Test]
    public async Task Identifiers_differing_only_in_letter_case_are_duplicates()
    {
        await using (var context = Database.CreateContext())
            await new AnimalRepository(context).AddAsync(TestData.Animal("DEER-T-777", "First"));

        await using var second = Database.CreateContext();
        var ex = Assert.ThrowsAsync<DbUpdateException>(
            () => new AnimalRepository(second).AddAsync(TestData.Animal("deer-t-777", "Second")));

        Assert.That(((PostgresException)ex!.InnerException!).SqlState, Is.EqualTo(PostgresErrorCodes.UniqueViolation));
    }

    [Test]
    public async Task ExistsByIdentifier_ignores_letter_case()
    {
        await using (var context = Database.CreateContext())
            await new AnimalRepository(context).AddAsync(TestData.Animal("FOX-T-002"));

        await using var verify = Database.CreateContext();
        Assert.That(await new AnimalRepository(verify).ExistsByIdentifierAsync("fox-t-002"), Is.True);
    }

    [Test]
    public async Task ExistsByIdentifier_reflects_stored_rows()
    {
        await using (var context = Database.CreateContext())
            await new AnimalRepository(context).AddAsync(TestData.Animal("FOX-T-001"));

        await using var read = Database.CreateContext();
        var repository = new AnimalRepository(read);

        var existing = await repository.ExistsByIdentifierAsync("FOX-T-001");
        var missing  = await repository.ExistsByIdentifierAsync("FOX-T-999");

        Assert.Multiple(() =>
        {
            Assert.That(existing, Is.True);
            Assert.That(missing, Is.False);
        });
    }

    [Test]
    public async Task Update_persists_changed_details_and_update_timestamp()
    {
        var animal = TestData.Animal(name: "Before");
        await using (var context = Database.CreateContext())
            await new AnimalRepository(context).AddAsync(animal);

        await using (var context = Database.CreateContext())
        {
            var repository = new AnimalRepository(context);
            var tracked = await repository.GetByIdAsync(animal.Id);
            tracked!.UpdateDetails("After", Species.Fox, AnimalHealthStatus.Dead, "Updated");
            await repository.UpdateAsync(tracked);
        }

        await using var read = Database.CreateContext();
        var loaded = await new AnimalRepository(read).GetByIdAsync(animal.Id);
        Assert.Multiple(() =>
        {
            Assert.That(loaded!.Name, Is.EqualTo("After"));
            Assert.That(loaded.Species, Is.EqualTo(Species.Fox));
            Assert.That(loaded.HealthStatus, Is.EqualTo(AnimalHealthStatus.Dead));
            Assert.That(loaded.UpdatedAtUtc, Is.Not.Null);
        });
    }

    [Test]
    public async Task Delete_removes_the_row()
    {
        var animal = TestData.Animal();
        await using (var context = Database.CreateContext())
            await new AnimalRepository(context).AddAsync(animal);

        await using (var context = Database.CreateContext())
        {
            var repository = new AnimalRepository(context);
            await repository.DeleteAsync((await repository.GetByIdAsync(animal.Id))!);
        }

        await using var read = Database.CreateContext();
        Assert.That(await new AnimalRepository(read).GetByIdAsync(animal.Id), Is.Null);
    }

    [Test]
    public async Task GetAll_is_ordered_by_name()
    {
        await using (var context = Database.CreateContext())
        {
            var repository = new AnimalRepository(context);
            await repository.AddAsync(TestData.Animal("T-3", "Charlie"));
            await repository.AddAsync(TestData.Animal("T-1", "Alpha"));
            await repository.AddAsync(TestData.Animal("T-2", "Bravo"));
        }

        await using var read = Database.CreateContext();
        var all = await new AnimalRepository(read).GetAllAsync();

        Assert.That(all.Select(a => a.Name), Is.EqualTo(new[] { "Alpha", "Bravo", "Charlie" }));
    }

    [Test]
    public async Task Search_filters_by_species_and_health_status()
    {
        await using (var context = Database.CreateContext())
        {
            var repository = new AnimalRepository(context);
            await repository.AddAsync(TestData.Animal("T-1", "Wolf healthy", Species.Wolf, AnimalHealthStatus.Healthy));
            await repository.AddAsync(TestData.Animal("T-2", "Wolf injured", Species.Wolf, AnimalHealthStatus.Injured));
            await repository.AddAsync(TestData.Animal("T-3", "Bear injured", Species.Bear, AnimalHealthStatus.Injured));
        }

        await using var read = Database.CreateContext();
        var (items, total) = await new AnimalRepository(read).SearchAsync(
            new AnimalFilter { Species = Species.Wolf, HealthStatus = AnimalHealthStatus.Injured });

        Assert.Multiple(() =>
        {
            Assert.That(total, Is.EqualTo(1));
            Assert.That(items.Single().Name, Is.EqualTo("Wolf injured"));
        });
    }

    [Test]
    public async Task Search_term_matches_name_or_identifier_case_insensitively()
    {
        await using (var context = Database.CreateContext())
        {
            var repository = new AnimalRepository(context);
            await repository.AddAsync(TestData.Animal("BEAR-T-001", "Brown Giant"));
            await repository.AddAsync(TestData.Animal("WOLF-T-002", "Grey Hunter"));
            await repository.AddAsync(TestData.Animal("DEER-T-003", "Red Stag"));
        }

        await using var read = Database.CreateContext();
        var searches = new AnimalRepository(read);
        var byName = await searches.SearchAsync(new AnimalFilter { SearchTerm = "gREY" });
        var byIdentifier = await searches.SearchAsync(new AnimalFilter { SearchTerm = "bear-t" });

        Assert.Multiple(() =>
        {
            Assert.That(byName.Items.Select(a => a.Identifier), Is.EqualTo(new[] { "WOLF-T-002" }));
            Assert.That(byIdentifier.Items.Select(a => a.Identifier), Is.EqualTo(new[] { "BEAR-T-001" }));
        });
    }

    [Test]
    public async Task Search_pages_results_and_reports_the_total_count()
    {
        await using (var context = Database.CreateContext())
        {
            var repository = new AnimalRepository(context);
            foreach (var name in new[] { "A", "B", "C", "D", "E" })
                await repository.AddAsync(TestData.Animal($"T-{name}", name));
        }

        await using var read = Database.CreateContext();
        var (items, total) = await new AnimalRepository(read).SearchAsync(new AnimalFilter { Page = 2, PageSize = 2 });

        Assert.Multiple(() =>
        {
            Assert.That(total, Is.EqualTo(5));
            Assert.That(items.Select(a => a.Name), Is.EqualTo(new[] { "C", "D" }));
        });
    }
}
