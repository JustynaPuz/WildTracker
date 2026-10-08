using WildTracker.Contracts.Common;
using WildTracker.Contracts.DTOs;

namespace WildTracker.Integration.Tests.API.Clients;

public sealed class StatsClient(HttpClient http) : ApiClientBase(http)
{
    private const string Base = "api/stats";

    public Task<ApiResponse<StatsSummaryDto>> GetSummaryAsync() =>
        GetAsync<StatsSummaryDto>($"{Base}/summary");

    public Task<ApiResponse<CollectionResponse<SightingsBySpeciesDto>>> GetBySpeciesAsync() =>
        GetAsync<CollectionResponse<SightingsBySpeciesDto>>($"{Base}/by-species");

    public Task<ApiResponse<CollectionResponse<SightingsByMonthDto>>> GetByMonthAsync(int? months = null) =>
        GetAsync<CollectionResponse<SightingsByMonthDto>>(WithQuery($"{Base}/by-month", ("months", months)));
}
