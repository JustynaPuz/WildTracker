using WildTracker.Contracts.Common;
using WildTracker.Contracts.DTOs;
using WildTracker.Contracts.Requests;

namespace WildTracker.Integration.Tests.API.Clients;

public sealed class AnimalsClient(HttpClient http) : ApiClientBase(http)
{
    private const string Base = "api/animals";

    public Task<ApiResponse<CollectionResponse<AnimalDto>>> GetAllAsync() =>
        GetAsync<CollectionResponse<AnimalDto>>(Base);

    public Task<ApiResponse<PagedResult<AnimalDto>>> SearchAsync(AnimalSearchRequest request) =>
        GetAsync<PagedResult<AnimalDto>>(WithQuery($"{Base}/search",
            ("species",      request.Species),
            ("healthStatus", request.HealthStatus),
            ("searchTerm",   request.SearchTerm),
            ("page",         request.Page),
            ("pageSize",     request.PageSize)));

    public Task<ApiResponse<AnimalDto>> GetAsync(Guid id) =>
        GetAsync<AnimalDto>($"{Base}/{id}");

    public Task<ApiResponse<CollectionResponse<MovementPointDto>>> GetMovementAsync(Guid id, int? limit = null) =>
        GetAsync<CollectionResponse<MovementPointDto>>(WithQuery($"{Base}/{id}/movement", ("limit", limit)));

    public Task<ApiResponse<AnimalDto>> CreateAsync(CreateAnimalRequest request) =>
        PostAsync<AnimalDto>(Base, request);

    /// <summary>Sends an arbitrary JSON body, e.g. values the typed request cannot express.</summary>
    public Task<ApiResponse<AnimalDto>> CreateRawAsync(object body) =>
        PostAsync<AnimalDto>(Base, body);

    public Task<ApiResponse<AnimalDto>> UpdateAsync(Guid id, UpdateAnimalRequest request) =>
        PutAsync<AnimalDto>($"{Base}/{id}", request);

    public Task<ApiResponse> DeleteAsync(Guid id) =>
        DeleteAsync($"{Base}/{id}");
}
