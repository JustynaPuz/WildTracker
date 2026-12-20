using WildTracker.Domain.Entities;
using WildTracker.Domain.Queries;

namespace WildTracker.Domain.Repositories;

public interface IAnimalRepository
{
    Task<Animal?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Animal>> GetAllAsync(CancellationToken cancellationToken = default);
    /// <summary>Identifiers are unique regardless of letter case.</summary>
    Task<bool> ExistsByIdentifierAsync(string identifier, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<Animal> Items, int TotalCount)> SearchAsync(AnimalFilter filter, CancellationToken cancellationToken = default);
    Task AddAsync(Animal entity, CancellationToken cancellationToken = default);
    Task UpdateAsync(Animal entity, CancellationToken cancellationToken = default);
    Task DeleteAsync(Animal entity, CancellationToken cancellationToken = default);
}
