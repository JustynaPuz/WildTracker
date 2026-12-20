using WildTracker.Contracts.DTOs;
using WildTracker.Domain.Enums;

namespace WildTracker.Application.Interfaces;

public interface IUserService
{
    Task<IReadOnlyList<AppUserDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<AppUserDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<AppUserDto> ChangeRoleAsync(Guid id, UserRole role, Guid actingUserId, CancellationToken cancellationToken = default);
    Task<AppUserDto> ActivateAsync(Guid id, CancellationToken cancellationToken = default);
    Task<AppUserDto> DeactivateAsync(Guid id, Guid actingUserId, CancellationToken cancellationToken = default);
}
