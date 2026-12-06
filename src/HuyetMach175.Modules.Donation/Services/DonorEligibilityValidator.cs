using HuyetMach175.Api.Data.Entities;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;

namespace HuyetMach175.Modules.Donation.Services;

public static class DonorEligibilityValidator
{
    public const int MinAge = 18;
    public const int MaxAge = 60;
    public const int MinDonationIntervalDays = 84;

    public static int? CalculateAge(DateOnly dateOfBirth, DateOnly targetDate)
    {
        if (dateOfBirth == default)
        {
            return null;
        }

        var age = targetDate.Year - dateOfBirth.Year;
        if (dateOfBirth > targetDate.AddYears(-age))
        {
            age--;
        }

        return age;
    }

    public static string? GetEligibilityError(Donor donor, DateOnly targetDate)
    {
        ArgumentNullException.ThrowIfNull(donor);

        var age = CalculateAge(donor.DateOfBirth, targetDate);
        if (!age.HasValue || age.Value < MinAge || age.Value > MaxAge)
        {
            var ageText = age.HasValue ? $"{age.Value} tuổi" : "chưa xác định ngày sinh";
            return $"Người hiến máu ({ageText}) không nằm trong độ tuổi quy định hiến máu ({MinAge} - {MaxAge} tuổi theo Thông tư 26/2013/TT-BYT).";
        }

        if (donor.LastDonationDate.HasValue)
        {
            var daysSinceLast = targetDate.DayNumber - donor.LastDonationDate.Value.DayNumber;
            if (daysSinceLast < MinDonationIntervalDays)
            {
                var nextEligible = donor.LastDonationDate.Value.AddDays(MinDonationIntervalDays);
                var daysRemaining = MinDonationIntervalDays - daysSinceLast;
                return $"Người hiến chưa đủ khoảng cách tối thiểu {MinDonationIntervalDays} ngày tính đến ngày {targetDate:dd/MM/yyyy}. Lần hiến gần nhất là {donor.LastDonationDate.Value:dd/MM/yyyy}. Cần chờ thêm {daysRemaining} ngày (ngày sớm nhất có thể hiến: {nextEligible:dd/MM/yyyy}).";
            }
        }

        return null;
    }

    public static void ValidateDonorEligibility(Donor donor, DateOnly targetDate)
    {
        var error = GetEligibilityError(donor, targetDate);
        if (error != null)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, error);
        }
    }
}
