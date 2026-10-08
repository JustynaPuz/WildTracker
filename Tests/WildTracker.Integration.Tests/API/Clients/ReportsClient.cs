using WildTracker.Contracts.Common;
using WildTracker.Contracts.DTOs;
using WildTracker.Contracts.Requests;

namespace WildTracker.Integration.Tests.API.Clients;

public sealed class ReportsClient(HttpClient http) : ApiClientBase(http)
{
    private const string Base = "api/reports";

    public Task<ApiResponse<PagedResult<SightingReportDto>>> SearchAsync(SightingReportSearchRequest request) =>
        GetAsync<PagedResult<SightingReportDto>>(WithQuery(Base,
            ("animalId",         request.AnimalId),
            ("animalSearchTerm", request.AnimalSearchTerm),
            ("species",          request.Species),
            ("reportedByUserId", request.ReportedByUserId),
            ("status",           request.Status),
            ("from",             request.From),
            ("to",               request.To),
            ("page",             request.Page),
            ("pageSize",         request.PageSize)));

    public Task<ApiResponse<SightingReportDto>> GetAsync(Guid id) =>
        GetAsync<SightingReportDto>($"{Base}/{id}");

    public Task<ApiResponse<SightingReportDto>> CreateAsync(CreateSightingReportRequest request) =>
        PostAsync<SightingReportDto>(Base, request);

    public Task<ApiResponse<SightingReportDto>> UpdateAsync(Guid id, UpdateSightingReportRequest request) =>
        PutAsync<SightingReportDto>($"{Base}/{id}", request);

    public Task<ApiResponse<SightingReportDto>> ApproveAsync(Guid id) =>
        PostAsync<SightingReportDto>($"{Base}/{id}/approve");

    public Task<ApiResponse<SightingReportDto>> RejectAsync(Guid id) =>
        PostAsync<SightingReportDto>($"{Base}/{id}/reject");

    public Task<ApiResponse<SightingReportDto>> ResolveAsync(Guid id) =>
        PostAsync<SightingReportDto>($"{Base}/{id}/resolve");

    public Task<ApiResponse> DeleteAsync(Guid id) =>
        DeleteAsync($"{Base}/{id}");
}
