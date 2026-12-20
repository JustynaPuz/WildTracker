using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using WildTracker.Infrastructure.Persistence;
using WildTracker.Infrastructure.Persistence.Repositories;
using WildTracker.Integration.Tests.Persistence.Support;

namespace WildTracker.Integration.Tests.Persistence.Tests;

/// <summary>EfUnitOfWork against a real PostgreSQL transaction: commit, rollback and nesting.</summary>
[TestFixture]
public class UnitOfWorkTests : PersistenceTestBase
{
    private async Task<int> AnimalCountAsync()
    {
        await using var context = Database.CreateContext();
        return await context.Animals.CountAsync();
    }

    [Test]
    public async Task Successful_action_is_committed_and_returns_its_result()
    {
        var animal = TestData.Animal("UOW-001");
        await using (var context = Database.CreateContext())
        {
            var uow = new EfUnitOfWork(context);
            var result = await uow.ExecuteInTransactionAsync(async ct =>
            {
                await new AnimalRepository(context).AddAsync(animal, ct);
                return "done";
            });

            Assert.That(result, Is.EqualTo("done"));
        }

        Assert.That(await AnimalCountAsync(), Is.EqualTo(1));
    }

    [Test]
    public async Task Exception_rolls_back_everything_written_inside_the_action()
    {
        await using (var context = Database.CreateContext())
        {
            var uow = new EfUnitOfWork(context);
            var repo = new AnimalRepository(context);

            Assert.ThrowsAsync<InvalidOperationException>(() => uow.ExecuteInTransactionAsync(async ct =>
            {
                await repo.AddAsync(TestData.Animal("UOW-A"), ct);   // saved inside the transaction
                await repo.AddAsync(TestData.Animal("UOW-B"), ct);
                throw new InvalidOperationException("boom");
            }));
        }

        Assert.That(await AnimalCountAsync(), Is.EqualTo(0), "no partial write may survive a failed action");
    }

    [Test]
    public async Task Database_error_in_a_later_step_rolls_back_the_earlier_ones()
    {
        await using (var setup = Database.CreateContext())
            await new AnimalRepository(setup).AddAsync(TestData.Animal("UOW-DUP"));

        await using (var context = Database.CreateContext())
        {
            var uow = new EfUnitOfWork(context);
            var repo = new AnimalRepository(context);

            Assert.ThrowsAsync<DbUpdateException>(() => uow.ExecuteInTransactionAsync(async ct =>
            {
                await repo.AddAsync(TestData.Animal("UOW-FIRST"), ct);
                await repo.AddAsync(TestData.Animal("uow-dup"), ct);   // citext: duplicates UOW-DUP
            }));
        }

        await using var read = Database.CreateContext();
        Assert.That(await read.Animals.Select(a => a.Identifier).ToListAsync(), Is.EqualTo(new[] { "UOW-DUP" }));
    }

    [Test]
    public async Task Nested_call_joins_the_outer_transaction_and_is_rolled_back_with_it()
    {
        await using (var context = Database.CreateContext())
        {
            var uow = new EfUnitOfWork(context);
            var repo = new AnimalRepository(context);

            Assert.ThrowsAsync<InvalidOperationException>(() => uow.ExecuteInTransactionAsync(async outer =>
            {
                await uow.ExecuteInTransactionAsync(async inner =>
                {
                    await repo.AddAsync(TestData.Animal("UOW-INNER"), inner);
                });
                throw new InvalidOperationException("outer fails after inner completed");
            }));
        }

        Assert.That(await AnimalCountAsync(), Is.EqualTo(0), "the inner action must not commit on its own");
    }

    [Test]
    public async Task Nested_call_commits_with_the_outer_transaction()
    {
        await using (var context = Database.CreateContext())
        {
            var uow = new EfUnitOfWork(context);
            var repo = new AnimalRepository(context);

            await uow.ExecuteInTransactionAsync(async outer =>
            {
                await repo.AddAsync(TestData.Animal("UOW-OUTER"), outer);
                await uow.ExecuteInTransactionAsync(async inner =>
                {
                    await repo.AddAsync(TestData.Animal("UOW-INNER"), inner);
                });
            });
        }

        Assert.That(await AnimalCountAsync(), Is.EqualTo(2));
    }

    [Test]
    public async Task Cancelled_token_aborts_without_writing()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await using (var context = Database.CreateContext())
        {
            var uow = new EfUnitOfWork(context);
            Assert.CatchAsync<OperationCanceledException>(() => uow.ExecuteInTransactionAsync(async ct =>
            {
                await new AnimalRepository(context).AddAsync(TestData.Animal("UOW-CANCEL"), ct);
            }, cts.Token));
        }

        Assert.That(await AnimalCountAsync(), Is.EqualTo(0));
    }
}
