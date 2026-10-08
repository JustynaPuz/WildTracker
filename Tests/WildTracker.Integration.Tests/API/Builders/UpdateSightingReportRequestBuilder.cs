using WildTracker.Contracts.Requests;
using WildTracker.Domain.Enums;

namespace WildTracker.Integration.Tests.API.Builders;

public sealed class UpdateSightingReportRequestBuilder
{
    private DateTime _observedAtUtc = DateTime.UtcNow.AddHours(-2);
    private ReportType _reportType = ReportType.Injury;
    private SightingSource _source = SightingSource.CameraTrap;
    private double _latitude = 50.1;
    private double _longitude = 21.2;
    private string? _region = "Podkarpackie";
    private string? _forestDistrict = "Bieszczady";
    private string? _description = "Updated by integration test";

    public UpdateSightingReportRequestBuilder ObservedAt(DateTime utc)       { _observedAtUtc = utc;  return this; }
    public UpdateSightingReportRequestBuilder WithReportType(ReportType t)   { _reportType = t;       return this; }
    public UpdateSightingReportRequestBuilder WithSource(SightingSource s)   { _source = s;           return this; }
    public UpdateSightingReportRequestBuilder At(double lat, double lon)     { _latitude = lat; _longitude = lon; return this; }
    public UpdateSightingReportRequestBuilder WithRegion(string? r)          { _region = r;           return this; }
    public UpdateSightingReportRequestBuilder WithForestDistrict(string? d)  { _forestDistrict = d;   return this; }
    public UpdateSightingReportRequestBuilder WithDescription(string? d)     { _description = d;      return this; }

    public UpdateSightingReportRequest Build() => new()
    {
        ObservedAtUtc  = _observedAtUtc,
        ReportType     = _reportType,
        Source         = _source,
        Latitude       = _latitude,
        Longitude      = _longitude,
        Region         = _region,
        ForestDistrict = _forestDistrict,
        Description    = _description,
    };
}
