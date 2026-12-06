using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Donation.DTOs.Campaigns;
using HuyetMach175.Modules.Donation.Services;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;

namespace HuyetMach175.UnitTests.Donation;

public class OperatingDaysTests
{
    [Theory]
    [InlineData("FRI,MON,WED", "MON,WED,FRI")]
    [InlineData("mon, wed, sun", "MON,WED,SUN")]
    [InlineData("2,4,6,8", "MON,WED,FRI,SUN")]
    [InlineData("2, 3, CN", "MON,TUE,SUN")]
    public void ValidateAndNormalizeOperatingDays_NormalizesValidInputs(string input, string expected)
    {
        var validator = new CampaignValidator();

        var actual = validator.ValidateAndNormalizeOperatingDays(CampaignType.RECURRING, input);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void ValidateAndNormalizeOperatingDays_ReturnsNull_ForEventCampaign()
    {
        var validator = new CampaignValidator();

        var actual = validator.ValidateAndNormalizeOperatingDays(CampaignType.EVENT, "MON,WED");

        Assert.Null(actual);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("MON,INVALID")]
    [InlineData("9")]
    public void ValidateAndNormalizeOperatingDays_Throws400_ForInvalidRecurringInputs(string? input)
    {
        var validator = new CampaignValidator();

        var ex = Assert.Throws<HttpException>(() =>
            validator.ValidateAndNormalizeOperatingDays(CampaignType.RECURRING, input));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Theory]
    [InlineData("MON,WED,FRI", "2026-12-07")] // Monday
    [InlineData("2,4,6", "2026-12-09")]       // Legacy DB Wednesday ("4")
    [InlineData("8", "2026-12-13")]           // Legacy DB Sunday ("8")
    public async Task ValidateSlotAsync_AllowsMatchingOperatingDays_IncludingLegacy(string operatingDays, string appointmentDateIso)
    {
        await using var db = TestDbContextFactory.Create();
        var validator = new AppointmentValidator(db);

        var campaign = new DonationCampaign
        {
            CampaignName = "Điểm hiến định kỳ",
            LocationName = "BV 175",
            CampaignType = CampaignType.RECURRING,
            OperatingDays = operatingDays,
            StartDate = new DateOnly(2026, 12, 1),
            EndDate = new DateOnly(2026, 12, 31),
            TargetDonations = 100,
            Status = CampaignStatus.APPROVED,
            CreatedBy = Guid.NewGuid()
        };
        var slot = new DonationCampaignSlot
        {
            Campaign = campaign,
            StartTime = new TimeOnly(7, 30),
            EndTime = new TimeOnly(9, 0),
            Capacity = 20
        };
        db.DonationCampaigns.Add(campaign);
        db.DonationCampaignSlots.Add(slot);
        await db.SaveChangesAsync();

        var resolved = await validator.ValidateSlotAsync(slot.SlotId, DateOnly.Parse(appointmentDateIso));

        Assert.NotNull(resolved);
    }

    [Fact]
    public async Task ValidateSlotAsync_Throws400_WhenDateIsNotInOperatingDays()
    {
        await using var db = TestDbContextFactory.Create();
        var validator = new AppointmentValidator(db);

        var campaign = new DonationCampaign
        {
            CampaignName = "Điểm hiến định kỳ",
            LocationName = "BV 175",
            CampaignType = CampaignType.RECURRING,
            OperatingDays = "MON,WED,FRI",
            StartDate = new DateOnly(2026, 12, 1),
            EndDate = new DateOnly(2026, 12, 31),
            TargetDonations = 100,
            Status = CampaignStatus.APPROVED,
            CreatedBy = Guid.NewGuid()
        };
        var slot = new DonationCampaignSlot
        {
            Campaign = campaign,
            StartTime = new TimeOnly(7, 30),
            EndTime = new TimeOnly(9, 0),
            Capacity = 20
        };
        db.DonationCampaigns.Add(campaign);
        db.DonationCampaignSlots.Add(slot);
        await db.SaveChangesAsync();

        // 2026-12-08 is Tuesday (TUE)
        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            validator.ValidateSlotAsync(slot.SlotId, new DateOnly(2026, 12, 8)));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Fact]
    public async Task CreateCampaignAsync_StoresNormalizedOperatingDays()
    {
        await using var db = TestDbContextFactory.Create();
        var user = new User
        {
            Username = "creator",
            PasswordHash = "hash",
            FullName = "Creator",
            IsActive = true
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var service = new CampaignsService(db, new CampaignValidator());
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var created = await service.CreateCampaignAsync(new CreateCampaignRequest
        {
            CampaignName = "Điểm hiến BV175",
            LocationName = "BV 175",
            CampaignType = CampaignType.RECURRING,
            OperatingDays = "6,2,4",
            StartDate = today.AddDays(1),
            EndDate = today.AddDays(30),
            TargetDonations = 50,
            Slots =
            [
                new CreateCampaignSlotDto
                {
                    StartTime = new TimeOnly(7, 30),
                    EndTime = new TimeOnly(9, 0),
                    Capacity = 20
                }
            ]
        }, user.UserId);

        Assert.Equal("MON,WED,FRI", created.OperatingDays);
    }
}
