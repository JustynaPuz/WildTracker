namespace WildTracker.Domain.Common;

public static class UtcDateTime
{
    /// <summary>
    /// PostgreSQL 'timestamp with time zone' accepts only UTC values. A timestamp sent without an offset
    /// arrives with Kind=Unspecified and is treated as UTC; one sent with an offset is converted to UTC.
    /// </summary>
    public static DateTime Normalize(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc   => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _                  => DateTime.SpecifyKind(value, DateTimeKind.Utc),
    };
}
