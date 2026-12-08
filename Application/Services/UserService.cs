using WildTracker.Application.Exceptions;
using WildTracker.Application.Interfaces;
using WildTracker.Application.Mappers;
using WildTracker.Contracts.DTOs;
using WildTracker.Domain.Enums;
using WildTracker.Domain.Repositories;

namespace WildTracker.Application.Services;

public class UserService : IUserService
{
    private readonly IAppUserRepository _repo;

    public UserService(IAppUserRepository repo) => _repo = repo;

    public async Task<IReadOnlyList<AppUserDto>> GetAllAsync()
    {
        var users = await _repo.GetAllAsync();
        return users.Select(UserMapper.ToDto).ToList();
    }

    public async Task<AppUserDto> GetByIdAsync(Guid id)
    {
        var user = await _repo.GetByIdAsync(id)
            ?? throw new NotFoundException($"User with id '{id}' was not found.");

        return UserMapper.ToDto(user);
    }

    public async Task<AppUserDto> ChangeRoleAsync(Guid id, UserRole role, Guid actingUserId)
    {
        var user = await _repo.GetByIdAsync(id)
            ?? throw new NotFoundException($"User with id '{id}' was not found.");

        // blocking changes to your own account also guarantees that one active Admin always remains
        if (user.Id == actingUserId && user.Role != role)
            throw new ConflictException("You cannot change your own role.");

        user.ChangeRole(role);
        await _repo.UpdateAsync(user);
        return UserMapper.ToDto(user);
    }

    public async Task<AppUserDto> ActivateAsync(Guid id)
    {
        var user = await _repo.GetByIdAsync(id)
            ?? throw new NotFoundException($"User with id '{id}' was not found.");

        user.Activate();
        await _repo.UpdateAsync(user);
        return UserMapper.ToDto(user);
    }

    public async Task<AppUserDto> DeactivateAsync(Guid id, Guid actingUserId)
    {
        var user = await _repo.GetByIdAsync(id)
            ?? throw new NotFoundException($"User with id '{id}' was not found.");

        if (user.Id == actingUserId)
            throw new ConflictException("You cannot deactivate your own account.");

        user.Deactivate();
        await _repo.UpdateAsync(user);
        return UserMapper.ToDto(user);
    }
}
