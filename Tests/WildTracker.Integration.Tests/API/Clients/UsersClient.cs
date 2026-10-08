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

    /// <summary>Sends an arbitrary JSON body, e.g. a role value the enum does not define.</summary>
    public Task<ApiResponse<AppUserDto>> ChangeRoleRawAsync(Guid id, object body) =>
        PutAsync<AppUserDto>($"{Base}/{id}/role", body);

    public Task<ApiResponse<AppUserDto>> ActivateAsync(Guid id) =>
        PostAsync<AppUserDto>($"{Base}/{id}/activate");

    public Task<ApiResponse<AppUserDto>> DeactivateAsync(Guid id) =>
        PostAsync<AppUserDto>($"{Base}/{id}/deactivate");
}
