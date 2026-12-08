using WildTracker.Contracts.DTOs;
using WildTracker.Contracts.Requests;
using WildTracker.Domain.Enums;
using WildTracker.Integration.Tests.API.Builders;
using WildTracker.Integration.Tests.API.Clients;

namespace WildTracker.Integration.Tests.API.Data;

/// <summary>
/// "Given" step: creates prerequisite data through the API as Admin.
/// Every call creates fresh, uniquely named data, so tests stay independent of each other and of the seed.
/// </summary>
public sealed class ApiTestData(WildTrackerApiClient admin)
{
    public async Task<AnimalDto> AnimalAsync(Action<CreateAnimalRequestBuilder>? configure = null)
    {
        var builder = new CreateAnimalRequestBuilder();
        configure?.Invoke(builder);
        return (await admin.Animals.CreateAsync(builder.Build())).Body;
    }

    /// <summary>Creates a report and drives it through the API to the requested status.</summary>
    public async Task<SightingReportDto> ReportAsync(
        ReportStatus status = ReportStatus.Pending,
        Action<CreateSightingReportRequestBuilder>? configure = null)
    {
        var animal  = await AnimalAsync();
        var builder = new CreateSightingReportRequestBuilder().ForAnimal(animal.Id);
        // only reports that require action can be resolved, so a Resolved report is an Injury unless configured otherwise
        if (status == ReportStatus.Resolved) builder.WithReportType(ReportType.Injury);
        configure?.Invoke(builder);

        var report = (await admin.Reports.CreateAsync(builder.Build())).Body;

        return status switch
        {
            ReportStatus.Pending  => report,
            ReportStatus.Verified => (await admin.Reports.ApproveAsync(report.Id)).Body,
            ReportStatus.Rejected => (await admin.Reports.RejectAsync(report.Id)).Body,
            ReportStatus.Resolved => await ApproveThenResolveAsync(report.Id),
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
        };
    }

    /// <summary>
    /// Registers a fresh Viewer. Use it whenever a test changes a user (role, activation),
    /// so the seeded accounts that other tests log in with are never touched.
    /// </summary>
    public async Task<(RegisterRequest Credentials, AuthResponseDto Session)> UserAsync()
    {
        var credentials = new RegisterRequestBuilder().Build();
        return (credentials, (await admin.Auth.RegisterAsync(credentials)).Body);
    }

    public async Task<ObservationNoteDto> NoteAsync(Guid reportId, string content = "Integration test note") =>
        (await admin.Notes.CreateAsync(reportId, new CreateObservationNoteRequest { Content = content })).Body;

    private async Task<SightingReportDto> ApproveThenResolveAsync(Guid reportId)
    {
        _ = (await admin.Reports.ApproveAsync(reportId)).Body;
        return (await admin.Reports.ResolveAsync(reportId)).Body;
    }
}
