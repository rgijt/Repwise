namespace Repwise.Web.Services;

/// <summary>Conversions between the device's local time and stored instants.</summary>
public static class LocalTime
{
    public static DateTimeOffset FromLocal(DateTime local)
    {
        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        return new DateTimeOffset(unspecified, TimeZoneInfo.Local.GetUtcOffset(unspecified));
    }

    public static DateTime ToLocal(DateTimeOffset instant) =>
        DateTime.SpecifyKind(TimeZoneInfo.ConvertTime(instant, TimeZoneInfo.Local).DateTime, DateTimeKind.Unspecified);
}
