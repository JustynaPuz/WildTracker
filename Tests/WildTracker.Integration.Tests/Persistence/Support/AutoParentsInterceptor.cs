using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using WildTracker.Domain.Entities;
using WildTracker.Domain.Enums;

namespace WildTracker.Integration.Tests.Persistence.Support;

/// <summary>
/// The database enforces foreign keys, but most repository tests only care about one table and use random ids
/// for the animal, reporter or author. This interceptor inserts a placeholder row for every referenced parent that
/// does not exist yet, so such tests need no extra arrange code. Tests that are about the foreign keys themselves
/// create their context with autoParents: false.
/// </summary>
internal sealed class AutoParentsInterceptor : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is { } context)
            AddMissingParentsAsync(context, CancellationToken.None).GetAwaiter().GetResult();
        return result;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is { } context)
            await AddMissingParentsAsync(context, cancellationToken);
        return result;
    }

    internal static async Task AddMissingParentsAsync(DbContext context, CancellationToken cancellationToken)
    {
        var added = context.ChangeTracker.Entries().Where(e => e.State == EntityState.Added).ToList();

        var animalIds = added.Select(e => e.Entity).OfType<SightingReport>().Select(r => r.AnimalId).ToHashSet();
        var userIds = added.Select(e => e.Entity).OfType<SightingReport>().Select(r => r.ReportedByUserId)
            .Concat(added.Select(e => e.Entity).OfType<ObservationNote>().Select(n => n.AuthorUserId))
            .ToHashSet();

        // parents that are being added in the same save need no placeholder
        animalIds.ExceptWith(added.Select(e => e.Entity).OfType<Animal>().Select(a => a.Id));
        userIds.ExceptWith(added.Select(e => e.Entity).OfType<AppUser>().Select(u => u.Id));

        foreach (var id in animalIds.ToList())
        {
            if (await context.Set<Animal>().AnyAsync(a => a.Id == id, cancellationToken))
                continue;

            var animal = new Animal($"AUTO-{id:N}", "Auto parent", Species.Other, AnimalHealthStatus.Healthy, null);
            context.Entry(animal).Property(nameof(Animal.Id)).CurrentValue = id;
            context.Add(animal);
        }

        foreach (var id in userIds.ToList())
        {
            if (await context.Set<AppUser>().AnyAsync(u => u.Id == id, cancellationToken))
                continue;

            var user = new AppUser("Auto", "Parent", $"auto-{id:N}@test.local", "hashed_password");
            context.Entry(user).Property(nameof(AppUser.Id)).CurrentValue = id;
            context.Add(user);
        }
    }
}
