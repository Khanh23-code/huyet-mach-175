using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Donation.DTOs.Campaigns;
using HuyetMach175.Modules.Donation.Services;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace HuyetMach175.UnitTests.Donation;

public class CampaignAndAppointmentGuardsTests
{
    private static async Task<User> SeedActiveUserAsync(ApplicationDbContext db, string username = "mgt")
    {
        var user = new User
        {
            Username = username,
            PasswordHash = "hash",
            FullName = "Manager",
            IsActive = true
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private static CreateCampaignRequest ValidCreateRequest()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return new CreateCampaignRequest
        {
            CampaignName = "Chiến dịch Test",
            LocationName = "BV 175",
            CampaignType = CampaignType.EVENT,
            StartDate = today.AddDays(1),
            EndDate = today.AddDays(2),
            TargetDonations = 50,
            MaxCapacity = 80,
            Slots =
            [
                new CreateCampaignSlotDto
                {
                    StartTime = new TimeOnly(7, 30),
                    EndTime = new TimeOnly(9, 0),
                    Capacity = 40
                },
                new CreateCampaignSlotDto
                {
                    StartTime = new TimeOnly(9, 0),
                    EndTime = new TimeOnly(11, 0),
                    Capacity = 40
                }
            ]
        };
    }

    [Fact]
    public async Task CreateCampaignAsync_Throws400_WhenMaxCapacityLessThanTargetDonations()
    {
        await using var db = TestDbContextFactory.Create();
        var user = await SeedActiveUserAsync(db);
        var service = new CampaignsService(db, new CampaignValidator());

        var req = ValidCreateRequest();
        req.TargetDonations = 100;
        req.MaxCapacity = 80;

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.CreateCampaignAsync(req, user.UserId));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Fact]
    public async Task CreateCampaignAsync_Throws400_WhenSlotsEmptyOrExceed12()
    {
        await using var db = TestDbContextFactory.Create();
        var user = await SeedActiveUserAsync(db);
        var service = new CampaignsService(db, new CampaignValidator());

        var reqEmpty = ValidCreateRequest();
        reqEmpty.Slots = [];
        var ex1 = await Assert.ThrowsAsync<HttpException>(() =>
            service.CreateCampaignAsync(reqEmpty, user.UserId));
        Assert.Equal(StatusCodes.Status400BadRequest, ex1.StatusCode);

        var req13 = ValidCreateRequest();
        req13.Slots = Enumerable.Range(0, 13)
            .Select(i => new CreateCampaignSlotDto
            {
                StartTime = new TimeOnly(7 + i, 0),
                EndTime = new TimeOnly(7 + i, 30),
                Capacity = 10
            })
            .ToList();
        var ex2 = await Assert.ThrowsAsync<HttpException>(() =>
            service.CreateCampaignAsync(req13, user.UserId));
        Assert.Equal(StatusCodes.Status400BadRequest, ex2.StatusCode);
    }

    [Fact]
    public async Task CreateCampaignAsync_Throws400_WhenSlotTimeInvalidOrOverlappingOrBadCapacity()
    {
        await using var db = TestDbContextFactory.Create();
        var user = await SeedActiveUserAsync(db);
        var service = new CampaignsService(db, new CampaignValidator());

        // End <= Start
        var reqBadTime = ValidCreateRequest();
        reqBadTime.Slots =
        [
            new CreateCampaignSlotDto { StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(9, 0), Capacity = 20 }
        ];
        await Assert.ThrowsAsync<HttpException>(() => service.CreateCampaignAsync(reqBadTime, user.UserId));

        // Overlapping slots
        var reqOverlap = ValidCreateRequest();
        reqOverlap.Slots =
        [
            new CreateCampaignSlotDto { StartTime = new TimeOnly(7, 30), EndTime = new TimeOnly(9, 30), Capacity = 20 },
            new CreateCampaignSlotDto { StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(11, 0), Capacity = 20 }
        ];
        await Assert.ThrowsAsync<HttpException>(() => service.CreateCampaignAsync(reqOverlap, user.UserId));

        // Capacity out of 1..1000
        var reqBadCap = ValidCreateRequest();
        reqBadCap.Slots =
        [
            new CreateCampaignSlotDto { StartTime = new TimeOnly(7, 30), EndTime = new TimeOnly(9, 0), Capacity = 0 }
        ];
        await Assert.ThrowsAsync<HttpException>(() => service.CreateCampaignAsync(reqBadCap, user.UserId));
    }

    [Fact]
    public async Task UpdateCampaignAsync_PreservesSlotWithAppointments_AndRejectsRemovingBookedSlot()
    {
        await using var db = TestDbContextFactory.Create();
        var user = await SeedActiveUserAsync(db);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var slot1 = new DonationCampaignSlot { StartTime = new TimeOnly(7, 30), EndTime = new TimeOnly(9, 0), Capacity = 20 };
        var slot2 = new DonationCampaignSlot { StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(11, 0), Capacity = 20 };
        var campaign = new DonationCampaign
        {
            CampaignName = "Draft With Appt",
            LocationName = "BV 175",
            CampaignType = CampaignType.EVENT,
            StartDate = today.AddDays(1),
            EndDate = today.AddDays(2),
            TargetDonations = 20,
            Status = CampaignStatus.DRAFT,
            CreatedBy = user.UserId,
            Slots = [slot1, slot2]
        };
        var donor = new Donor
        {
            CitizenId = "079088000001",
            FullName = "Booked Donor",
            DateOfBirth = today.AddYears(-25),
            Gender = "Nam",
            PhoneNumber = "0908800001"
        };
        var appt = new DonationAppointment
        {
            Donor = donor,
            CampaignSlot = slot1,
            AppointmentDate = today.AddDays(1),
            QrCodeToken = "HM175-KEEP-SLOT",
            Status = AppointmentStatus.BOOKED
        };
        db.DonationCampaigns.Add(campaign);
        db.Donors.Add(donor);
        db.DonationAppointments.Add(appt);
        await db.SaveChangesAsync();

        var service = new CampaignsService(db, new CampaignValidator());

        // Attempting to remove slot1 (which has an appointment) throws 400
        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateCampaignAsync(campaign.CampaignId, new UpdateCampaignRequest
            {
                CampaignName = "Draft Updated",
                LocationName = "BV 175",
                CampaignType = CampaignType.EVENT,
                StartDate = campaign.StartDate,
                EndDate = campaign.EndDate,
                TargetDonations = 20,
                Slots = [new CreateCampaignSlotDto { StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(11, 0), Capacity = 30 }]
            }));
        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);

        // Keeping slot1 (updating capacity) preserves SlotId on existing appointment
        await service.UpdateCampaignAsync(campaign.CampaignId, new UpdateCampaignRequest
        {
            CampaignName = "Draft Updated",
            LocationName = "BV 175",
            CampaignType = CampaignType.EVENT,
            StartDate = campaign.StartDate,
            EndDate = campaign.EndDate,
            TargetDonations = 20,
            Slots = [new CreateCampaignSlotDto { StartTime = new TimeOnly(7, 30), EndTime = new TimeOnly(9, 0), Capacity = 35 }]
        });

        var refreshedAppt = await db.DonationAppointments.AsNoTracking().FirstAsync(a => a.AppointmentId == appt.AppointmentId);
        Assert.Equal(slot1.SlotId, refreshedAppt.SlotId);
    }

    [Fact]
    public async Task CancelCampaignAsync_CancelsBookedAppointments_AndBlocksWhenActiveSessionExists()
    {
        await using var db = TestDbContextFactory.Create();
        var user = await SeedActiveUserAsync(db);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var slot = new DonationCampaignSlot { StartTime = new TimeOnly(7, 30), EndTime = new TimeOnly(9, 0), Capacity = 20 };
        var campaign = new DonationCampaign
        {
            CampaignName = "Cancel Test",
            LocationName = "BV 175",
            CampaignType = CampaignType.EVENT,
            StartDate = today,
            EndDate = today.AddDays(1),
            TargetDonations = 20,
            Status = CampaignStatus.IN_PROGRESS,
            CreatedBy = user.UserId,
            Slots = [slot]
        };
        var donor1 = new Donor { CitizenId = "079088000010", FullName = "Booked", DateOfBirth = today.AddYears(-25), Gender = "Nam", PhoneNumber = "0908800010" };
        var donor2 = new Donor { CitizenId = "079088000011", FullName = "InSession", DateOfBirth = today.AddYears(-26), Gender = "Nữ", PhoneNumber = "0908800011" };
        var bookedAppt = new DonationAppointment { Donor = donor1, CampaignSlot = slot, AppointmentDate = today, QrCodeToken = "HM175-B1", Status = AppointmentStatus.BOOKED };
        var activeAppt = new DonationAppointment { Donor = donor2, CampaignSlot = slot, AppointmentDate = today, QrCodeToken = "HM175-S1", Status = AppointmentStatus.CHECKED_IN };
        var activeSession = new DonationSession { Appointment = activeAppt, TargetVolumeMl = TargetVolume.VOL_350, Status = SessionStatus.WAITING_COLLECTION };

        db.DonationCampaigns.Add(campaign);
        db.Donors.AddRange(donor1, donor2);
        db.DonationAppointments.AddRange(bookedAppt, activeAppt);
        db.DonationSessions.Add(activeSession);
        await db.SaveChangesAsync();

        var service = new CampaignsService(db, new CampaignValidator());

        // Blocked while WAITING_COLLECTION session exists
        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.CancelCampaignAsync(campaign.CampaignId, new CancelCampaignRequest { Reason = "Thời tiết xấu bất khả kháng" }, user.UserId));
        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);

        // Complete the session, then cancel succeeds and cancels BOOKED appointment
        activeSession.Status = SessionStatus.COMPLETED;
        await db.SaveChangesAsync();

        var res = await service.CancelCampaignAsync(
            campaign.CampaignId,
            new CancelCampaignRequest { Reason = "Thời tiết xấu bất khả kháng" },
            user.UserId);

        Assert.Equal(CampaignStatus.CANCELLED, res.Status);
        var updatedBooked = await db.DonationAppointments.AsNoTracking().FirstAsync(a => a.AppointmentId == bookedAppt.AppointmentId);
        Assert.Equal(AppointmentStatus.CANCELLED, updatedBooked.Status);
    }

    [Fact]
    public async Task UpdateCampaignStatusAsync_BlocksCompleted_WhenWaitingSessionOrPendingCheckedInExists()
    {
        await using var db = TestDbContextFactory.Create();
        var user = await SeedActiveUserAsync(db);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var slot = new DonationCampaignSlot { StartTime = new TimeOnly(7, 30), EndTime = new TimeOnly(9, 0), Capacity = 20 };
        var campaign = new DonationCampaign
        {
            CampaignName = "Complete Guard Test",
            LocationName = "BV 175",
            CampaignType = CampaignType.EVENT,
            StartDate = today,
            EndDate = today,
            TargetDonations = 10,
            Status = CampaignStatus.IN_PROGRESS,
            CreatedBy = user.UserId,
            Slots = [slot]
        };
        var donor = new Donor { CitizenId = "079088000020", FullName = "Waiting", DateOfBirth = today.AddYears(-24), Gender = "Nam", PhoneNumber = "0908800020" };
        var appt = new DonationAppointment { Donor = donor, CampaignSlot = slot, AppointmentDate = today, QrCodeToken = "HM175-WAIT", Status = AppointmentStatus.CHECKED_IN };
        db.DonationCampaigns.Add(campaign);
        db.Donors.Add(donor);
        db.DonationAppointments.Add(appt);
        await db.SaveChangesAsync();

        var service = new CampaignsService(db, new CampaignValidator());

        // Blocked while CHECKED_IN donor has pending screening
        var ex1 = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateCampaignStatusAsync(campaign.CampaignId, new UpdateCampaignStatusRequest { Status = CampaignStatus.COMPLETED }, user.UserId));
        Assert.Equal(StatusCodes.Status400BadRequest, ex1.StatusCode);

        // Qualified -> WAITING_COLLECTION session -> still blocked
        var survey = new PreScreeningSurvey { AppointmentId = appt.AppointmentId, ScreeningStatus = ScreeningStatus.QUALIFIED };
        var session = new DonationSession { AppointmentId = appt.AppointmentId, TargetVolumeMl = TargetVolume.VOL_350, Status = SessionStatus.WAITING_COLLECTION };
        db.PreScreeningSurveys.Add(survey);
        db.DonationSessions.Add(session);
        await db.SaveChangesAsync();

        var ex2 = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateCampaignStatusAsync(campaign.CampaignId, new UpdateCampaignStatusRequest { Status = CampaignStatus.COMPLETED }, user.UserId));
        Assert.Equal(StatusCodes.Status400BadRequest, ex2.StatusCode);

        // Once session is COMPLETED, campaign can complete
        session.Status = SessionStatus.COMPLETED;
        await db.SaveChangesAsync();

        var completed = await service.UpdateCampaignStatusAsync(
            campaign.CampaignId,
            new UpdateCampaignStatusRequest { Status = CampaignStatus.COMPLETED },
            user.UserId);
        Assert.Equal(CampaignStatus.COMPLETED, completed.Status);
    }

    [Fact]
    public async Task CancelAppointmentAsync_Throws400_WhenAppointmentIsNoShow()
    {
        await using var db = TestDbContextFactory.Create();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var donor = new Donor { CitizenId = "079088000030", FullName = "NoShow", DateOfBirth = today.AddYears(-24), Gender = "Nam", PhoneNumber = "0908800030" };
        var appt = new DonationAppointment
        {
            Donor = donor,
            AppointmentDate = today,
            QrCodeToken = "HM175-NOSHOW",
            Status = AppointmentStatus.NO_SHOW
        };
        db.Donors.Add(donor);
        db.DonationAppointments.Add(appt);
        await db.SaveChangesAsync();

        var service = new AppointmentsService(db, new AppointmentValidator(db));

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.CancelAppointmentAsync(appt.AppointmentId, null));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("abcd")]
    public void ValidateApprovable_Throws400_WhenRejectedWithShortReason(string? reason)
    {
        var validator = new CampaignValidator();
        var campaign = new DonationCampaign
        {
            CampaignName = "Test",
            LocationName = "BV 175",
            Status = CampaignStatus.PENDING_APPROVAL
        };

        var ex = Assert.Throws<HttpException>(() => validator.ValidateApprovable(campaign, false, reason));
        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Fact]
    public void ValidateApprovable_Throws400_WhenRejectedWithReasonExceeding255Chars()
    {
        var validator = new CampaignValidator();
        var campaign = new DonationCampaign
        {
            CampaignName = "Test",
            LocationName = "BV 175",
            Status = CampaignStatus.PENDING_APPROVAL
        };

        var ex = Assert.Throws<HttpException>(() => validator.ValidateApprovable(campaign, false, new string('A', 256)));
        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }
}
