using WildTracker.Contracts.DTOs;
using WildTracker.Contracts.Requests;

namespace WildTracker.Integration.Tests.API.Clients;

public sealed class AuthClient(HttpClient http) : ApiClientBase(http)
{
    public Task<ApiResponse<AuthResponseDto>> LoginAsync(LoginRequest request) =>
        PostAsync<AuthResponseDto>("api/auth/login", request);

    public Task<ApiResponse<AuthResponseDto>> RegisterAsync(RegisterRequest request) =>
        PostAsync<AuthResponseDto>("api/auth/register", request);
}
