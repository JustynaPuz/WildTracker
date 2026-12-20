using WildTracker.Application.Exceptions;
using WildTracker.Application.Interfaces;
using WildTracker.Application.Mappers;
using WildTracker.Contracts.DTOs;
using WildTracker.Domain.Entities;
using WildTracker.Domain.Enums;
using WildTracker.Domain.Repositories;

namespace WildTracker.Application.Services;

public class UserService : IUserService
{
    private readonly IAppUserRepository _repo;

    public UserService(IAppUserRepository repo) => _repo = repo;

    public async Task<IReadOnlyList<AppUserDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var users = await _repo.GetAllAsync(cancellationToken);
        return users.Select(UserMapper.ToDto).ToList();
    }

    public async Task<AppUserDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var user = await GetUserOrThrowAsync(id, cancellationToken);
        return UserMapper.ToDto(user);
    }

    public async Task<AppUserDto> ChangeRoleAsync(Guid id, UserRole role, Guid actingUserId, CancellationToken cancellationToken = default)
    {
        var user = await GetUserOrThrowAsync(id, cancellationToken);

        // an admin cannot lock themselves out; two admins changing each other's role at the same moment can still
        // leave no admin, which only a database-level rule could prevent
        if (user.Id == actingUserId && user.Role != role)
            throw new ConflictException("You cannot change your own role.");

        user.ChangeRole(role);
        await _repo.UpdateAsync(user, cancellationToken);
        return UserMapper.ToDto(user);
    }

    public async Task<AppUserDto> ActivateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var user = await GetUserOrThrowAsync(id, cancellationToken);

        user.Activate();
        await _repo.UpdateAsync(user, cancellationToken);
        return UserMapper.ToDto(user);
    }

    public async Task<AppUserDto> DeactivateAsync(Guid id, Guid actingUserId, CancellationToken cancellationToken = default)
    {
        var user = await GetUserOrThrowAsync(id, cancellationToken);

        if (user.Id == actingUserId)
            throw new ConflictException("You cannot deactivate your own account.");

        user.Deactivate();
        await _repo.UpdateAsync(user, cancellationToken);
        return UserMapper.ToDto(user);
    }

    private async Task<AppUser> GetUserOrThrowAsync(Guid id, CancellationToken cancellationToken) =>
        await _repo.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"User with id '{id}' was not found.");
}
