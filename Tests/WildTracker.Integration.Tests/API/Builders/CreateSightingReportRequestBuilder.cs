using WildTracker.Contracts.Requests;
using WildTracker.Domain.Enums;

namespace WildTracker.Integration.Tests.API.Builders;

public sealed class CreateSightingReportRequestBuilder
{
    private Guid _animalId = Guid.Empty;
    private DateTime _observedAtUtc = DateTime.UtcNow.AddHours(-1);
    private ReportType _reportType = ReportType.Sighting;
    private SightingSource _source = SightingSource.Manual;
    private double _latitude = 52.7;
    private double _longitude = 23.9;
    private string? _region = "Podlaskie";
    private string? _forestDistrict = "Białowieża";
    private string? _description = "Integration test sighting";

    public CreateSightingReportRequestBuilder ForAnimal(Guid animalId)          { _animalId = animalId;      return this; }
    public CreateSightingReportRequestBuilder ObservedAt(DateTime utc)          { _observedAtUtc = utc;      return this; }
    public CreateSightingReportRequestBuilder WithReportType(ReportType t)      { _reportType = t;           return this; }
    public CreateSightingReportRequestBuilder WithSource(SightingSource s)      { _source = s;               return this; }
    public CreateSightingReportRequestBuilder At(double lat, double lon)        { _latitude = lat; _longitude = lon; return this; }
    public CreateSightingReportRequestBuilder WithRegion(string? r)             { _region = r;               return this; }
    public CreateSightingReportRequestBuilder WithForestDistrict(string? d)     { _forestDistrict = d;       return this; }
    public CreateSightingReportRequestBuilder WithDescription(string? d)        { _description = d;          return this; }

    public CreateSightingReportRequest Build() => new()
    {
        AnimalId       = _animalId,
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
