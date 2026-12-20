using WildTracker.Domain.Common;

namespace WildTracker.Domain.ValueObjects;

public sealed class LocationDetails : IEquatable<LocationDetails>
{
    private LocationDetails() { } // required by EF Core

    public Coordinates Coordinates { get; private set; } = null!;
    public string? Region { get; private set; }
    public string? ForestDistrict { get; private set; }

    public LocationDetails(Coordinates coordinates, string? region = null, string? forestDistrict = null)
    {
        Coordinates    = coordinates ?? throw new ArgumentNullException(nameof(coordinates));
        Region         = DomainGuard.OptionalString(region,         nameof(region),         100);
        ForestDistrict = DomainGuard.OptionalString(forestDistrict, nameof(forestDistrict), 100);
    }

    public bool Equals(LocationDetails? other)
    {
        if (other is null)
        {
            return false;
        }

        return Coordinates.Equals(other.Coordinates)
            && Region == other.Region
            && ForestDistrict == other.ForestDistrict;
    }

    public override bool Equals(object? obj)
    {
        return obj is LocationDetails other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Coordinates, Region, ForestDistrict);
    }

}