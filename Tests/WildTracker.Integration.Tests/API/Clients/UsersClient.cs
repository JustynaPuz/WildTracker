using WildTracker.Contracts.Common;
using WildTracker.Contracts.DTOs;
using WildTracker.Contracts.Requests;

namespace WildTracker.Integration.Tests.API.Clients;

public sealed class UsersClient(HttpClient http) : ApiClientBase(http)
{
    private const string Base = "api/users";

    public Task<ApiResponse<CollectionResponse<AppUserDto>>> GetAllAsync() =>
        GetAsync<CollectionResponse<AppUserDto>>(Base);

    public Task<ApiResponse<AppUserDto>> GetAsync(Guid id) =>
        GetAsync<AppUserDto>($"{Base}/{id}");

    public Task<ApiResponse<AppUserDto>> ChangeRoleAsync(Guid id, UpdateUserRoleRequest request) =>
        PutAsync<AppUserDto>($"{Base}/{id}/role", request);

    public Task<ApiResponse<AppUserDto>> ActivateAsync(Guid id) =>
        PostAsync<AppUserDto>($"{Base}/{id}/activate");

    public Task<ApiResponse<AppUserDto>> DeactivateAsync(Guid id) =>
        PostAsync<AppUserDto>($"{Base}/{id}/deactivate");
}
