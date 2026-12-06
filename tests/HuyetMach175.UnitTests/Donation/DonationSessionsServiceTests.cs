using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Donation.DTOs.Appointments;
using HuyetMach175.Modules.Donation.DTOs.Sessions;
using HuyetMach175.Modules.Donation.Services;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace HuyetMach175.UnitTests.Donation;

public class DonationSessionsServiceTests
{
    [Fact]
    public async Task CompleteCollectionAsync_Throws400_WhenCompletedWithoutStartCollection()
    {
        await using var db = TestDbContextFactory.Create();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var donor = new Donor
        {
            CitizenId = "079066000001",
            FullName = "No Start Donor",
            DateOfBirth = today.AddYears(-25),
            Gender = "Nam",
            PhoneNumber = "0906600001",
            BloodType = BloodType.O,
            RhFactor = RhFactor.POSITIVE
        };
        var appt = new DonationAppointment
        {
            Donor = donor,
            AppointmentDate = today,
            QrCodeToken = "HM175-NO-START",
            Status = AppointmentStatus.CHECKED_IN
        };
        var session = new DonationSession
        {
            Appointment = appt,
            TargetVolumeMl = TargetVolume.VOL_350,
            Status = SessionStatus.WAITING_COLLECTION
        };
        db.Donors.Add(donor);
        db.DonationAppointments.Add(appt);
        db.DonationSessions.Add(session);
        await db.SaveChangesAsync();

        var service = new DonationSessionsService(db);

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.CompleteCollectionAsync(
                session.SessionId,
                new UpdateCollectionRequest { Status = SessionStatus.COMPLETED, ActualVolumeMl = 350 },
                Guid.NewGuid()));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Fact]
    public async Task CompleteCollectionAsync_SucceedsAfterStartCollection_AndAllowsAbortWithoutStart()
    {
        await using var db = TestDbContextFactory.Create();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var phlebId = Guid.NewGuid();
        var donor1 = new Donor
        {
            CitizenId = "079066000002",
            FullName = "Started Donor",
            DateOfBirth = today.AddYears(-27),
            Gender = "Nữ",
            PhoneNumber = "0906600002",
            BloodType = BloodType.A,
            RhFactor = RhFactor.POSITIVE
        };
        var donor2 = new Donor
        {
            CitizenId = "079066000003",
            FullName = "Aborted Donor",
            DateOfBirth = today.AddYears(-28),
            Gender = "Nam",
            PhoneNumber = "0906600003",
            BloodType = BloodType.B,
            RhFactor = RhFactor.POSITIVE
        };
        var appt1 = new DonationAppointment { Donor = donor1, AppointmentDate = today, QrCodeToken = "HM175-START-OK", Status = AppointmentStatus.CHECKED_IN };
        var appt2 = new DonationAppointment { Donor = donor2, AppointmentDate = today, QrCodeToken = "HM175-ABORT-OK", Status = AppointmentStatus.CHECKED_IN };
        var s1 = new DonationSession { Appointment = appt1, TargetVolumeMl = TargetVolume.VOL_350, Status = SessionStatus.WAITING_COLLECTION };
        var s2 = new DonationSession { Appointment = appt2, TargetVolumeMl = TargetVolume.VOL_350, Status = SessionStatus.WAITING_COLLECTION };

        db.Donors.AddRange(donor1, donor2);
        db.DonationAppointments.AddRange(appt1, appt2);
        db.DonationSessions.AddRange(s1, s2);
        await db.SaveChangesAsync();

        var service = new DonationSessionsService(db);

        // Start then Complete succeeds
        var startRes = await service.StartCollectionAsync(s1.SessionId, phlebId);
        Assert.True(startRes.IsNewBag);

        var completeRes = await service.CompleteCollectionAsync(
            s1.SessionId,
            new UpdateCollectionRequest { Status = SessionStatus.COMPLETED, ActualVolumeMl = 350 },
            phlebId);
        Assert.Equal("COMPLETED", completeRes.Status);
        Assert.Equal(startRes.Barcode, completeRes.BloodBagId);

        // Abort without Start succeeds
        var abortRes = await service.CompleteCollectionAsync(
            s2.SessionId,
            new UpdateCollectionRequest { Status = SessionStatus.ABORTED, CollectionIncident = "Người hiến chóng mặt trước khi lấy máu" },
            phlebId);
        Assert.Equal("ABORTED", abortRes.Status);
    }

    [Fact]
    public async Task GetSessionsAsync_FiltersByCampaignId()
    {
        await using var db = TestDbContextFactory.Create();
        var today = DateOnly.FromDateTime(DateTime.Today);

        var c1 = new DonationCampaign
        {
            CampaignName = "Campaign 1",
            LocationName = "Site A",
            CampaignType = CampaignType.EVENT,
            StartDate = today,
            EndDate = today,
            TargetDonations = 50,
            Status = CampaignStatus.IN_PROGRESS,
            CreatedBy = Guid.NewGuid()
        };
        var c2 = new DonationCampaign
        {
            CampaignName = "Campaign 2",
            LocationName = "Site B",
            CampaignType = CampaignType.EVENT,
            StartDate = today,
            EndDate = today,
            TargetDonations = 50,
            Status = CampaignStatus.IN_PROGRESS,
            CreatedBy = Guid.NewGuid()
        };
        var slot1 = new DonationCampaignSlot { Campaign = c1, StartTime = new TimeOnly(7, 30), EndTime = new TimeOnly(9, 0), Capacity = 20 };
        var slot2 = new DonationCampaignSlot { Campaign = c2, StartTime = new TimeOnly(7, 30), EndTime = new TimeOnly(9, 0), Capacity = 20 };

        var d1 = new Donor { CitizenId = "079066000010", FullName = "Donor C1", DateOfBirth = today.AddYears(-25), Gender = "Nam", PhoneNumber = "0906600010" };
        var d2 = new Donor { CitizenId = "079066000011", FullName = "Donor C2", DateOfBirth = today.AddYears(-25), Gender = "Nữ", PhoneNumber = "0906600011" };

        var a1 = new DonationAppointment { Donor = d1, CampaignSlot = slot1, AppointmentDate = today, QrCodeToken = "HM175-C1", Status = AppointmentStatus.CHECKED_IN };
        var a2 = new DonationAppointment { Donor = d2, CampaignSlot = slot2, AppointmentDate = today, QrCodeToken = "HM175-C2", Status = AppointmentStatus.CHECKED_IN };

        var s1 = new DonationSession { Appointment = a1, TargetVolumeMl = TargetVolume.VOL_350, Status = SessionStatus.WAITING_COLLECTION };
        var s2 = new DonationSession { Appointment = a2, TargetVolumeMl = TargetVolume.VOL_350, Status = SessionStatus.WAITING_COLLECTION };

        db.DonationCampaigns.AddRange(c1, c2);
        db.DonationCampaignSlots.AddRange(slot1, slot2);
        db.Donors.AddRange(d1, d2);
        db.DonationAppointments.AddRange(a1, a2);
        db.DonationSessions.AddRange(s1, s2);
        await db.SaveChangesAsync();

        var service = new DonationSessionsService(db);
        var res = await service.GetSessionsAsync(new SessionQueueFilterDto
        {
            Date = today,
            CampaignId = c1.CampaignId
        });

        Assert.Single(res.Items);
        Assert.Equal("Donor C1", res.Items[0].DonorName);
    }

    [Theory]
    [InlineData(CampaignStatus.DRAFT)]
    [InlineData(CampaignStatus.CANCELLED)]
    [InlineData(CampaignStatus.COMPLETED)]
    public async Task CheckInAsync_Throws400_WhenCampaignNotOpenEvenIfCampaignIdOmitted(CampaignStatus status)
    {
        await using var db = TestDbContextFactory.Create();
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

        var campaign = new DonationCampaign
        {
            CampaignName = "Closed Campaign",
            LocationName = "BV 175",
            CampaignType = CampaignType.EVENT,
            StartDate = today,
            EndDate = today,
            TargetDonations = 20,
            Status = status,
            CreatedBy = Guid.NewGuid()
        };
        var slot = new DonationCampaignSlot { Campaign = campaign, StartTime = new TimeOnly(7, 30), EndTime = new TimeOnly(9, 0), Capacity = 20 };
        var donor = new Donor { CitizenId = "079066000020", FullName = "Donor Closed", DateOfBirth = today.AddYears(-24), Gender = "Nam", PhoneNumber = "0906600020" };
        var appt = new DonationAppointment { Donor = donor, CampaignSlot = slot, AppointmentDate = today, QrCodeToken = "HM175-CLOSED", Status = AppointmentStatus.BOOKED };

        db.DonationCampaigns.Add(campaign);
        db.DonationCampaignSlots.Add(slot);
        db.Donors.Add(donor);
        db.DonationAppointments.Add(appt);
        await db.SaveChangesAsync();

        var service = new CheckInService(db, new AppointmentValidator(db));

        // Omitting CampaignId must STILL block non-APPROVED/IN_PROGRESS campaigns
        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.CheckInAsync(new CheckInAppointmentRequest { QrCodeToken = "HM175-CLOSED" }));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Theory]
    [InlineData("UNKNOWN")]
    [InlineData("99")]
    public async Task GetSessionsAsync_Throws400_WhenStatusInvalid(string badStatus)
    {
        await using var db = TestDbContextFactory.Create();
        var service = new DonationSessionsService(db);

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.GetSessionsAsync(new SessionQueueFilterDto { Status = badStatus }));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }
}
