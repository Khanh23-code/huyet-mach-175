using HuyetMach175.Api.Data.Enums;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;

namespace HuyetMach175.Modules.Donation.Services;

public static class OperatingDaysHelper
{
    public static readonly string[] CanonicalOrder =
        ["MON", "TUE", "WED", "THU", "FRI", "SAT", "SUN"];

    private static readonly Dictionary<string, string> TokenMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["MON"] = "MON",
        ["2"] = "MON",
        ["T2"] = "MON",
        ["TUE"] = "TUE",
        ["3"] = "TUE",
        ["T3"] = "TUE",
        ["WED"] = "WED",
        ["4"] = "WED",
        ["T4"] = "WED",
        ["THU"] = "THU",
        ["5"] = "THU",
        ["T5"] = "THU",
        ["FRI"] = "FRI",
        ["6"] = "FRI",
        ["T6"] = "FRI",
        ["SAT"] = "SAT",
        ["7"] = "SAT",
        ["T7"] = "SAT",
        ["SUN"] = "SUN",
        ["8"] = "SUN",
        ["CN"] = "SUN"
    };

    public static string ToDayCode(DayOfWeek dayOfWeek) => dayOfWeek switch
    {
        DayOfWeek.Monday => "MON",
        DayOfWeek.Tuesday => "TUE",
        DayOfWeek.Wednesday => "WED",
        DayOfWeek.Thursday => "THU",
        DayOfWeek.Friday => "FRI",
        DayOfWeek.Saturday => "SAT",
        DayOfWeek.Sunday => "SUN",
        _ => throw new ArgumentOutOfRangeException(nameof(dayOfWeek), dayOfWeek, null)
    };

    public static string? ValidateAndNormalize(CampaignType campaignType, string? operatingDays)
    {
        if (campaignType != CampaignType.RECURRING)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(operatingDays))
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                "Đợt hiến máu định kỳ (RECURRING) bắt buộc phải chọn ít nhất 1 ngày hoạt động trong tuần (operatingDays).");
        }

        var rawTokens = operatingDays
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        if (rawTokens.Length == 0)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                "Đợt hiến máu định kỳ (RECURRING) bắt buộc phải chọn ít nhất 1 ngày hoạt động trong tuần (operatingDays).");
        }

        var normalizedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var token in rawTokens)
        {
            if (!TokenMap.TryGetValue(token, out var canonical))
            {
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    $"Giá trị ngày hoạt động không hợp lệ: '{token}'. Các giá trị hợp lệ là MON, TUE, WED, THU, FRI, SAT, SUN.");
            }
            normalizedSet.Add(canonical);
        }

        var ordered = CanonicalOrder.Where(normalizedSet.Contains);
        return string.Join(",", ordered);
    }

    public static IReadOnlySet<string> ParseNormalizedDays(string? operatingDays)
    {
        if (string.IsNullOrWhiteSpace(operatingDays))
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var token in operatingDays.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (TokenMap.TryGetValue(token, out var canonical))
            {
                set.Add(canonical);
            }
        }
        return set;
    }

    public static bool IsOperatingOn(string? operatingDays, DateOnly date)
    {
        var allowedDays = ParseNormalizedDays(operatingDays);
        if (allowedDays.Count == 0)
        {
            return false;
        }
        return allowedDays.Contains(ToDayCode(date.DayOfWeek));
    }
}
