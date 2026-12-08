using Microsoft.EntityFrameworkCore;
using Npgsql;
using NUnit.Framework;
using WildTracker.Domain.Enums;
using WildTracker.Infrastructure.Persistence.Repositories;
using WildTracker.Integration.Tests.Persistence.Support;

namespace WildTracker.Integration.Tests.Persistence.Tests;

[TestFixture]
public class AppUserRepositoryTests : PersistenceTestBase
{
    [Test]
    public async Task GetByEmail_ignores_letter_case()
    {
        var user = TestData.User("anna.nowak@example.com", role: UserRole.Ranger);
        await using (var context = Database.CreateContext())
            await new AppUserRepository(context).AddAsync(user);

        await using var read = Database.CreateContext();
        var loaded = await new AppUserRepository(read).GetByEmailAsync("Anna.Nowak@EXAMPLE.com");

        Assert.Multiple(() =>
        {
            Assert.That(loaded?.Id, Is.EqualTo(user.Id));
            Assert.That(loaded?.Role, Is.EqualTo(UserRole.Ranger));
            Assert.That(loaded?.IsActive, Is.True);
        });
    }

    [Test]
    public async Task Duplicate_email_is_rejected_by_the_unique_index()
    {
        await using (var context = Database.CreateContext())
            await new AppUserRepository(context).AddAsync(TestData.User("same@example.com"));

        await using var second = Database.CreateContext();
        var ex = Assert.ThrowsAsync<DbUpdateException>(
            () => new AppUserRepository(second).AddAsync(TestData.User("SAME@example.com", firstName: "Other")));

        Assert.That(ex!.InnerException, Is.InstanceOf<PostgresException>());
        Assert.That(((PostgresException)ex.InnerException!).SqlState, Is.EqualTo(PostgresErrorCodes.UniqueViolation));
    }

    [Test]
    public async Task Role_and_deactivation_are_persisted()
    {
        var user = TestData.User();
        await using (var context = Database.CreateContext())
            await new AppUserRepository(context).AddAsync(user);

        await using (var context = Database.CreateContext())
        {
            var users = new AppUserRepository(context);
            var tracked = await users.GetByIdAsync(user.Id);
            tracked!.ChangeRole(UserRole.Admin);
            tracked.Deactivate();
            await users.UpdateAsync(tracked);
        }

        var role = await Database.ScalarAsync<string>(
            "SELECT \"Role\" FROM \"Users\" WHERE \"Id\" = @id", ("id", user.Id));
        var active = await Database.ScalarAsync<bool>(
            "SELECT \"IsActive\" FROM \"Users\" WHERE \"Id\" = @id", ("id", user.Id));

        Assert.Multiple(() =>
        {
            Assert.That(role, Is.EqualTo("Admin"));
            Assert.That(active, Is.False);
        });
    }

    [Test]
    public async Task GetAll_is_ordered_by_last_name_then_first_name()
    {
        await using (var context = Database.CreateContext())
        {
            var users = new AppUserRepository(context);
            await users.AddAsync(TestData.User("c@example.com", "Zofia", "Nowak"));
            await users.AddAsync(TestData.User("a@example.com", "Adam", "Nowak"));
            await users.AddAsync(TestData.User("b@example.com", "Ewa", "Kowalska"));
        }

        await using var read = Database.CreateContext();
        var all = await new AppUserRepository(read).GetAllAsync();

        Assert.That(all.Select(u => u.Email), Is.EqualTo(new[] { "b@example.com", "a@example.com", "c@example.com" }));
    }
}
