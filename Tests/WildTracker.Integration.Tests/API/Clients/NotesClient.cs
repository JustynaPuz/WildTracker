using WildTracker.Contracts.Common;
using WildTracker.Contracts.DTOs;
using WildTracker.Contracts.Requests;

namespace WildTracker.Integration.Tests.API.Clients;

public sealed class NotesClient(HttpClient http) : ApiClientBase(http)
{
    private static string Base(Guid reportId) => $"api/reports/{reportId}/notes";

    public Task<ApiResponse<CollectionResponse<ObservationNoteDto>>> GetByReportAsync(Guid reportId) =>
        GetAsync<CollectionResponse<ObservationNoteDto>>(Base(reportId));

    public Task<ApiResponse<ObservationNoteDto>> GetAsync(Guid reportId, Guid noteId) =>
        GetAsync<ObservationNoteDto>($"{Base(reportId)}/{noteId}");

    public Task<ApiResponse<ObservationNoteDto>> CreateAsync(Guid reportId, CreateObservationNoteRequest request) =>
        PostAsync<ObservationNoteDto>(Base(reportId), request);

    public Task<ApiResponse<ObservationNoteDto>> UpdateAsync(Guid reportId, Guid noteId, UpdateObservationNoteRequest request) =>
        PutAsync<ObservationNoteDto>($"{Base(reportId)}/{noteId}", request);

    public Task<ApiResponse> DeleteAsync(Guid reportId, Guid noteId) =>
        DeleteAsync($"{Base(reportId)}/{noteId}");
}
