using WildTracker.Domain.Entities;

namespace WildTracker.Domain.Repositories;

public interface IAppUserRepository
{
    Task<AppUser?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<AppUser?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AppUser>> GetAllAsync(CancellationToken cancellationToken = default);
    Task AddAsync(AppUser entity, CancellationToken cancellationToken = default);
    Task UpdateAsync(AppUser entity, CancellationToken cancellationToken = default);
}
