using System.Text.Json;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Donation.DTOs.Surveys;
using HuyetMach175.Modules.Donation.Services;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;

namespace HuyetMach175.UnitTests.Donation;

public class SurveysServiceTests
{
    private static JsonElement ToJsonElement(object obj)
    {
        var json = JsonSerializer.Serialize(obj);
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    private static Dictionary<string, bool> CleanSurveyAnswers(bool q7 = false, bool q9 = false) => new()
    {
        ["q1_previous_donation"] = true,
        ["q2_chronic_diseases"] = false,
        ["q3_last_12_months"] = false,
        ["q4_last_6_months"] = false,
        ["q5_last_14_days"] = false,
        ["q6_last_7_days"] = false,
        ["q7_infectious_risk"] = q7,
        ["q8_unexplained_symptoms"] = false,
        ["q9_female_specific"] = q9
    };

    private static UpdateClinicalScreeningRequest ValidQualifiedRequest(
        decimal weightKg = 55m,
        int systolic = 120,
        int diastolic = 80,
        int pulse = 75,
        decimal hb = 130m,
        decimal temp = 36.6m,
        TargetVolume volume = TargetVolume.VOL_350,
        JsonElement? surveyAnswers = null) => new()
    {
        ScreeningStatus = ScreeningStatus.QUALIFIED,
        WeightKg = weightKg,
        SystolicBloodPressure = systolic,
        DiastolicBloodPressure = diastolic,
        Pulse = pulse,
        HemoglobinLevel = hb,
        BodyTemp = temp,
        RapidHbsAgNegative = true,
        TargetVolumeMl = volume,
        BloodType = BloodType.O,
        RhFactor = RhFactor.POSITIVE,
        SurveyAnswers = surveyAnswers
    };

    private static async Task<(Guid AppointmentId, Guid DoctorId)> SeedCheckedInAppointmentAsync(
        HuyetMach175.Api.Data.ApplicationDbContext db,
        string gender = "Nam",
        int age = 25,
        int? daysSinceLastDonation = null,
        string? preSubmittedSurveyJson = null)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var doctorId = Guid.NewGuid();
        var donor = new Donor
        {
            CitizenId = $"079{Random.Shared.Next(100000000, 999999999)}",
            FullName = "Nguyen Test",
            DateOfBirth = today.AddYears(-age),
            Gender = gender,
            PhoneNumber = $"09{Random.Shared.Next(10000000, 99999999)}",
            LastDonationDate = daysSinceLastDonation.HasValue ? today.AddDays(-daysSinceLastDonation.Value) : null
        };
        var appt = new DonationAppointment
        {
            Donor = donor,
            AppointmentDate = today,
            QrCodeToken = $"HM175-{Guid.NewGuid():N}",
            Status = AppointmentStatus.CHECKED_IN,
            IsWalkIn = preSubmittedSurveyJson == null
        };
        db.Donors.Add(donor);
        db.DonationAppointments.Add(appt);

        if (preSubmittedSurveyJson != null)
        {
            db.PreScreeningSurveys.Add(new PreScreeningSurvey
            {
                Appointment = appt,
                SurveyAnswers = preSubmittedSurveyJson,
                ScreeningStatus = ScreeningStatus.PENDING,
                SurveySubmittedAt = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync();
        return (appt.AppointmentId, doctorId);
    }

    [Fact]
    public async Task UpdateClinicalScreeningAsync_Succeeds_WhenFemale42Kg350MlHb125()
    {
        await using var db = TestDbContextFactory.Create();
        var (apptId, doctorId) = await SeedCheckedInAppointmentAsync(db, gender: "Nữ");
        var service = new SurveysService(db);

        var req = ValidQualifiedRequest(
            weightKg: 42m,
            hb: 125m,
            volume: TargetVolume.VOL_350,
            surveyAnswers: ToJsonElement(CleanSurveyAnswers()));

        var res = await service.UpdateClinicalScreeningAsync(apptId, req, doctorId);

        Assert.Equal("QUALIFIED", res.ScreeningStatus);
        Assert.NotNull(res.SessionId);
        Assert.Equal("WAITING_COLLECTION", res.SessionStatus);
    }

    [Fact]
    public async Task UpdateClinicalScreeningAsync_Throws400_WhenAnyClinicalMetricMissingForQualified()
    {
        await using var db = TestDbContextFactory.Create();
        var (apptId, doctorId) = await SeedCheckedInAppointmentAsync(db);
        var service = new SurveysService(db);

        var req = ValidQualifiedRequest(surveyAnswers: ToJsonElement(CleanSurveyAnswers()));
        req.Pulse = null;

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateClinicalScreeningAsync(apptId, req, doctorId));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Theory]
    [InlineData("Nam", 44.5)]
    [InlineData("Nữ", 41.5)]
    public async Task UpdateClinicalScreeningAsync_Throws400_WhenWeightBelowGenderMinimum(string gender, double weight)
    {
        await using var db = TestDbContextFactory.Create();
        var (apptId, doctorId) = await SeedCheckedInAppointmentAsync(db, gender: gender);
        var service = new SurveysService(db);

        var req = ValidQualifiedRequest(
            weightKg: (decimal)weight,
            volume: TargetVolume.VOL_250,
            surveyAnswers: ToJsonElement(CleanSurveyAnswers()));

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateClinicalScreeningAsync(apptId, req, doctorId));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Theory]
    [InlineData(59)]
    [InlineData(91)]
    public async Task UpdateClinicalScreeningAsync_Throws400_WhenPulseOutOfRange(int pulse)
    {
        await using var db = TestDbContextFactory.Create();
        var (apptId, doctorId) = await SeedCheckedInAppointmentAsync(db);
        var service = new SurveysService(db);

        var req = ValidQualifiedRequest(pulse: pulse, surveyAnswers: ToJsonElement(CleanSurveyAnswers()));

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateClinicalScreeningAsync(apptId, req, doctorId));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Theory]
    [InlineData(99, 70)]
    [InlineData(141, 80)]
    [InlineData(120, 59)]
    [InlineData(120, 91)]
    [InlineData(100, 100)] // Systolic <= Diastolic
    public async Task UpdateClinicalScreeningAsync_Throws400_WhenBloodPressureInvalid(int sys, int dia)
    {
        await using var db = TestDbContextFactory.Create();
        var (apptId, doctorId) = await SeedCheckedInAppointmentAsync(db);
        var service = new SurveysService(db);

        var req = ValidQualifiedRequest(systolic: sys, diastolic: dia, surveyAnswers: ToJsonElement(CleanSurveyAnswers()));

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateClinicalScreeningAsync(apptId, req, doctorId));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Fact]
    public async Task UpdateClinicalScreeningAsync_Throws400_WhenBodyTempAbove375()
    {
        await using var db = TestDbContextFactory.Create();
        var (apptId, doctorId) = await SeedCheckedInAppointmentAsync(db);
        var service = new SurveysService(db);

        var req = ValidQualifiedRequest(temp: 37.6m, surveyAnswers: ToJsonElement(CleanSurveyAnswers()));

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateClinicalScreeningAsync(apptId, req, doctorId));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Fact]
    public async Task UpdateClinicalScreeningAsync_Throws400_WhenVolumeExceeds9MlPerKg()
    {
        await using var db = TestDbContextFactory.Create();
        var (apptId, doctorId) = await SeedCheckedInAppointmentAsync(db, gender: "Nam");
        var service = new SurveysService(db);

        // 45 kg * 9 = 405 ml < 450 ml
        var req = ValidQualifiedRequest(
            weightKg: 45m,
            volume: TargetVolume.VOL_450,
            hb: 130m,
            surveyAnswers: ToJsonElement(CleanSurveyAnswers()));

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateClinicalScreeningAsync(apptId, req, doctorId));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Theory]
    [InlineData(TargetVolume.VOL_250, 119)]
    [InlineData(TargetVolume.VOL_350, 124)]
    [InlineData(TargetVolume.VOL_450, 124.5)]
    public async Task UpdateClinicalScreeningAsync_Throws400_WhenHemoglobinBelowThreshold(TargetVolume vol, double hb)
    {
        await using var db = TestDbContextFactory.Create();
        var (apptId, doctorId) = await SeedCheckedInAppointmentAsync(db);
        var service = new SurveysService(db);

        var req = ValidQualifiedRequest(
            weightKg: 60m,
            hb: (decimal)hb,
            volume: vol,
            surveyAnswers: ToJsonElement(CleanSurveyAnswers()));

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateClinicalScreeningAsync(apptId, req, doctorId));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Fact]
    public async Task UpdateClinicalScreeningAsync_Throws400_WhenWalkInSurveyIncompleteOrContainsNull()
    {
        await using var db = TestDbContextFactory.Create();
        var (apptId, doctorId) = await SeedCheckedInAppointmentAsync(db);
        var service = new SurveysService(db);

        var incomplete = new Dictionary<string, bool?>
        {
            ["q1_previous_donation"] = false,
            ["q2_chronic_diseases"] = false,
            ["q3_last_12_months"] = false,
            ["q4_last_6_months"] = false,
            ["q5_last_14_days"] = false,
            ["q6_last_7_days"] = false,
            ["q7_infectious_risk"] = false,
            ["q8_unexplained_symptoms"] = false,
            ["q9_female_specific"] = null
        };

        var req = ValidQualifiedRequest(surveyAnswers: ToJsonElement(incomplete));

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateClinicalScreeningAsync(apptId, req, doctorId));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task UpdateClinicalScreeningAsync_Throws400_WhenQ7OrQ9IsTrueForQualified(bool q7, bool q9)
    {
        await using var db = TestDbContextFactory.Create();
        var (apptId, doctorId) = await SeedCheckedInAppointmentAsync(db, gender: "Nữ");
        var service = new SurveysService(db);

        var req = ValidQualifiedRequest(surveyAnswers: ToJsonElement(CleanSurveyAnswers(q7: q7, q9: q9)));

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateClinicalScreeningAsync(apptId, req, doctorId));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Fact]
    public async Task UpdateClinicalScreeningAsync_Throws400_WhenPreSubmittedOnlineSurveyHasQ7TrueForQualified()
    {
        await using var db = TestDbContextFactory.Create();
        var json = JsonSerializer.Serialize(CleanSurveyAnswers(q7: true));
        var (apptId, doctorId) = await SeedCheckedInAppointmentAsync(db, preSubmittedSurveyJson: json);
        var service = new SurveysService(db);

        var req = ValidQualifiedRequest();

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateClinicalScreeningAsync(apptId, req, doctorId));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Fact]
    public async Task UpdateClinicalScreeningAsync_AllowsDeferred_WhenQ7IsTrueAndReasonProvided()
    {
        await using var db = TestDbContextFactory.Create();
        var (apptId, doctorId) = await SeedCheckedInAppointmentAsync(db);
        var service = new SurveysService(db);

        var res = await service.UpdateClinicalScreeningAsync(apptId, new UpdateClinicalScreeningRequest
        {
            ScreeningStatus = ScreeningStatus.DEFERRED,
            DeferralReason = "Có yếu tố nguy cơ ở câu 7",
            SurveyAnswers = ToJsonElement(CleanSurveyAnswers(q7: true))
        }, doctorId);

        Assert.Equal("DEFERRED", res.ScreeningStatus);
        Assert.Null(res.SessionId);
    }

    [Fact]
    public async Task UpdateClinicalScreeningAsync_Throws400_WhenDonorIneligibleForQualified()
    {
        await using var db = TestDbContextFactory.Create();
        var (apptId, doctorId) = await SeedCheckedInAppointmentAsync(db, age: 62);
        var service = new SurveysService(db);

        var req = ValidQualifiedRequest(surveyAnswers: ToJsonElement(CleanSurveyAnswers()));

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateClinicalScreeningAsync(apptId, req, doctorId));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Fact]
    public async Task UpdateClinicalScreeningAsync_Throws400_WhenAlreadyConcludedNotPending()
    {
        await using var db = TestDbContextFactory.Create();
        var (apptId, doctorId) = await SeedCheckedInAppointmentAsync(db);
        var service = new SurveysService(db);

        await service.UpdateClinicalScreeningAsync(apptId, new UpdateClinicalScreeningRequest
        {
            ScreeningStatus = ScreeningStatus.DEFERRED,
            DeferralReason = "Huyết áp thấp",
            SurveyAnswers = ToJsonElement(CleanSurveyAnswers())
        }, doctorId);

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateClinicalScreeningAsync(
                apptId,
                ValidQualifiedRequest(surveyAnswers: ToJsonElement(CleanSurveyAnswers())),
                doctorId));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Fact]
    public async Task UpdateClinicalScreeningAsync_Throws400_WhenSessionAbortedOrHasBloodBag()
    {
        await using var db = TestDbContextFactory.Create();
        var (apptId, doctorId) = await SeedCheckedInAppointmentAsync(
            db,
            preSubmittedSurveyJson: JsonSerializer.Serialize(CleanSurveyAnswers()));
        var session = new DonationSession
        {
            AppointmentId = apptId,
            TargetVolumeMl = TargetVolume.VOL_350,
            Status = SessionStatus.ABORTED
        };
        db.DonationSessions.Add(session);
        await db.SaveChangesAsync();

        var service = new SurveysService(db);

        var exAborted = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateClinicalScreeningAsync(apptId, ValidQualifiedRequest(), doctorId));
        Assert.Equal(StatusCodes.Status400BadRequest, exAborted.StatusCode);

        // Even if session was WAITING_COLLECTION, having a BloodBag must block changing screening
        session.Status = SessionStatus.WAITING_COLLECTION;
        var ct = new BloodComponentType
        {
            TypeCode = ComponentCode.WB,
            TypeName = "Máu toàn phần",
            LifeDays = 35
        };
        db.BloodComponentTypes.Add(ct);
        db.BloodBags.Add(new BloodBag
        {
            Barcode = "BAG-TEST-LOCK-001",
            SessionId = session.SessionId,
            ComponentType = ct,
            BloodType = BloodType.O,
            RhFactor = RhFactor.POSITIVE,
            VolumeMl = 350,
            CollectedAt = DateTime.UtcNow,
            ExpiredAt = DateTime.UtcNow.AddDays(35),
            Status = BagStatus.NEWLY_COLLECTED
        });
        await db.SaveChangesAsync();

        var exBag = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateClinicalScreeningAsync(apptId, new UpdateClinicalScreeningRequest
            {
                ScreeningStatus = ScreeningStatus.DEFERRED,
                DeferralReason = "Muốn hủy sau khi đã sinh túi"
            }, doctorId));
        Assert.Equal(StatusCodes.Status400BadRequest, exBag.StatusCode);
    }

    [Theory]
    [InlineData("INVALID_STATUS")]
    [InlineData("99")]
    public async Task GetScreeningQueueAsync_Throws400_WhenScreeningStatusInvalid(string badStatus)
    {
        await using var db = TestDbContextFactory.Create();
        var service = new SurveysService(db);

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.GetScreeningQueueAsync(new SurveyQueueFilterDto { ScreeningStatus = badStatus }));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }
}
