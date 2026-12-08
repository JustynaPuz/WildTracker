namespace WildTracker.Domain.Common;

internal static class DomainGuard
{
    internal static string RequiredString(string value, string paramName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("Value cannot be empty.", paramName);

        var trimmed = value.Trim();

        if (trimmed.Length > maxLength)
            throw new ArgumentException($"Value cannot exceed {maxLength} characters.", paramName);

        return trimmed;
    }

    internal static string? OptionalString(string? value, string paramName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();

        if (trimmed.Length > maxLength)
            throw new ArgumentException($"Value cannot exceed {maxLength} characters.", paramName);

        return trimmed;
    }

    /// <summary>
    /// PostgreSQL 'timestamp with time zone' accepts only UTC values. A timestamp sent without an offset
    /// arrives with Kind=Unspecified and is treated as UTC; one sent with an offset is converted to UTC.
    /// </summary>
    internal static DateTime Utc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc   => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _                  => DateTime.SpecifyKind(value, DateTimeKind.Utc),
    };

    internal static Guid RequiredGuid(Guid value, string paramName)
    {
        if (value == Guid.Empty)
            throw new ArgumentException("Value cannot be empty.", paramName);

        return value;
    }
}
