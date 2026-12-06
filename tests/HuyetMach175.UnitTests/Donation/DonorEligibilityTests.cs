using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Donation.DTOs.Appointments;
using HuyetMach175.Modules.Donation.Services;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;

namespace HuyetMach175.UnitTests.Donation;

public class DonorEligibilityTests
{
    private static DateOnly VietnamToday() => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

    [Theory]
    [InlineData(17)]
    [InlineData(61)]
    public void ValidateDonorEligibility_Throws400_WhenAgeOutOfRange(int ageYears)
    {
        var targetDate = new DateOnly(2026, 12, 15);
        var donor = new Donor
        {
            CitizenId = "079000000001",
            FullName = "Test Donor",
            DateOfBirth = targetDate.AddYears(-ageYears),
            Gender = "Nam",
            PhoneNumber = "0900000001"
        };

        var ex = Assert.Throws<HttpException>(() =>
            DonorEligibilityValidator.ValidateDonorEligibility(donor, targetDate));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Fact]
    public void ValidateDonorEligibility_Throws400_WhenIntervalLessThan84Days()
    {
        var targetDate = new DateOnly(2026, 12, 15);
        var donor = new Donor
        {
            CitizenId = "079000000002",
            FullName = "Test Donor",
            DateOfBirth = targetDate.AddYears(-25),
            Gender = "Nam",
            PhoneNumber = "0900000002",
            LastDonationDate = targetDate.AddDays(-83)
        };

        var ex = Assert.Throws<HttpException>(() =>
            DonorEligibilityValidator.ValidateDonorEligibility(donor, targetDate));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Theory]
    [InlineData(18, null)]
    [InlineData(60, 84)]
    public void ValidateDonorEligibility_Passes_OnValidBoundary(int ageYears, int? daysSinceLast)
    {
        var targetDate = new DateOnly(2026, 12, 15);
        var donor = new Donor
        {
            CitizenId = "079000000003",
            FullName = "Boundary Donor",
            DateOfBirth = targetDate.AddYears(-ageYears),
            Gender = "Nữ",
            PhoneNumber = "0900000003",
            LastDonationDate = daysSinceLast.HasValue ? targetDate.AddDays(-daysSinceLast.Value) : null
        };

        var ex = Record.Exception(() =>
            DonorEligibilityValidator.ValidateDonorEligibility(donor, targetDate));

        Assert.Null(ex);
    }

    [Fact]
    public async Task CreateAppointmentAsync_Throws400_WhenExistingDonorOver60()
    {
        await using var db = TestDbContextFactory.Create();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var donor = new Donor
        {
            CitizenId = "079000000010",
            FullName = "Older Donor",
            DateOfBirth = today.AddYears(-62),
            Gender = "Nam",
            PhoneNumber = "0900000010"
        };
        db.Donors.Add(donor);
        await db.SaveChangesAsync();

        var service = new AppointmentsService(db, new AppointmentValidator(db));

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.CreateAppointmentAsync(new CreateAppointmentRequest
            {
                DonorId = donor.DonorId,
                AppointmentDate = today.AddDays(1)
            }));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Fact]
    public async Task CheckInAsync_Throws400_WhenDonorUnder84Days()
    {
        await using var db = TestDbContextFactory.Create();
        var today = VietnamToday();
        var donor = new Donor
        {
            CitizenId = "079000000011",
            FullName = "Recent Donor",
            DateOfBirth = today.AddYears(-25),
            Gender = "Nam",
            PhoneNumber = "0900000011",
            LastDonationDate = today.AddDays(-40),
            TotalDonations = 1
        };
        var appt = new DonationAppointment
        {
            Donor = donor,
            AppointmentDate = today,
            QrCodeToken = "HM175-CHECKIN-TEST",
            Status = AppointmentStatus.BOOKED
        };
        db.Donors.Add(donor);
        db.DonationAppointments.Add(appt);
        await db.SaveChangesAsync();

        var service = new CheckInService(db, new AppointmentValidator(db));

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.CheckInAsync(new CheckInAppointmentRequest
            {
                QrCodeToken = "HM175-CHECKIN-TEST"
            }));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Fact]
    public async Task CreateWalkInAsync_Throws400_WhenDonorOver60()
    {
        await using var db = TestDbContextFactory.Create();
        var today = VietnamToday();
        var donor = new Donor
        {
            CitizenId = "079000000012",
            FullName = "WalkIn Senior",
            DateOfBirth = today.AddYears(-61),
            Gender = "Nữ",
            PhoneNumber = "0900000012"
        };
        db.Donors.Add(donor);
        await db.SaveChangesAsync();

        var service = new CheckInService(db, new AppointmentValidator(db));

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.CreateWalkInAsync(new CreateWalkInAppointmentRequest
            {
                DonorId = donor.DonorId
            }));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }
}
