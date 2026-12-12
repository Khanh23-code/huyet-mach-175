namespace HuyetMach175.SharedKernel.Common;

public interface IVietnamClock
{
    DateTime UtcNow { get; }
    DateTime VietnamNow { get; }
    DateOnly VietnamToday { get; }
    DateTime ToVietnamTime(DateTime utcDateTime);
}

public sealed class VietnamClock : IVietnamClock
{
    public static readonly TimeZoneInfo VietnamTimeZone = ResolveVietnamTimeZone();

    public DateTime UtcNow => DateTime.UtcNow;

    public DateTime VietnamNow => ConvertUtcToVietnam(DateTime.UtcNow);

    public DateOnly VietnamToday => DateOnly.FromDateTime(VietnamNow);

    public DateTime ToVietnamTime(DateTime utcDateTime) => ConvertUtcToVietnam(utcDateTime);

    public static DateTime ConvertUtcToVietnam(DateTime utcDateTime)
    {
        var utc = utcDateTime.Kind == DateTimeKind.Utc
            ? utcDateTime
            : DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(utc, VietnamTimeZone);
    }

    public static DateOnly CurrentVietnamToday() =>
        DateOnly.FromDateTime(ConvertUtcToVietnam(DateTime.UtcNow));

    private static TimeZoneInfo ResolveVietnamTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time"); // Windows
        }
        catch
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh"); // Linux/macOS
            }
            catch
            {
                return TimeZoneInfo.CreateCustomTimeZone("UTC+7", TimeSpan.FromHours(7), "Vietnam Standard Time", "Vietnam Standard Time");
            }
        }
    }
}
