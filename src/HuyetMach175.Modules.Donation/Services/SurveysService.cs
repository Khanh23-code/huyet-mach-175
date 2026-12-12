using System.Text.Json;
using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Donation.DTOs.Common;
using HuyetMach175.Modules.Donation.DTOs.Surveys;
using HuyetMach175.Modules.Donation.Mappings;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace HuyetMach175.Modules.Donation.Services;

public class SurveysService : ISurveysService
{
    private readonly ApplicationDbContext _context;
    private readonly IAuditContextAccessor? _auditContext;

    public SurveysService(ApplicationDbContext context, IAuditContextAccessor? auditContext = null)
    {
        _context = context;
        _auditContext = auditContext;
    }

    public async Task<PagedResult<SurveyQueueItemDto>> GetScreeningQueueAsync(SurveyQueueFilterDto filter)
    {
        if (filter.Page < 1)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Số trang (page) phải lớn hơn hoặc bằng 1.");
        }

        if (filter.PageSize < 1 || filter.PageSize > 100)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Kích thước trang (pageSize) phải nằm trong khoảng từ 1 đến 100.");
        }

        var targetDate = filter.Date ?? VietnamClock.CurrentVietnamToday();

        var query = _context.DonationAppointments
            .AsNoTracking()
            .Include(a => a.Donor)
            .Include(a => a.CampaignSlot)
                .ThenInclude(s => s!.Campaign)
            .Include(a => a.PreScreeningSurvey)
            .Where(a => a.Status == AppointmentStatus.CHECKED_IN && a.AppointmentDate == targetDate);

        if (filter.CampaignId.HasValue)
        {
            query = query.Where(a => a.CampaignSlot != null && a.CampaignSlot.CampaignId == filter.CampaignId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.ScreeningStatus))
        {
            var statusStr = filter.ScreeningStatus.Trim().ToUpperInvariant();
            if (!Enum.TryParse<ScreeningStatus>(statusStr, true, out var status) || !Enum.IsDefined(status))
            {
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    $"Trạng thái sàng lọc không hợp lệ: '{filter.ScreeningStatus}'. Giá trị hợp lệ: PENDING, QUALIFIED, DEFERRED, UNQUALIFIED.");
            }

            if (status == ScreeningStatus.PENDING)
            {
                query = query.Where(a =>
                    a.PreScreeningSurvey == null ||
                    a.PreScreeningSurvey.ScreeningStatus == ScreeningStatus.PENDING);
            }
            else
            {
                query = query.Where(a =>
                    a.PreScreeningSurvey != null &&
                    a.PreScreeningSurvey.ScreeningStatus == status);
            }
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var kw = filter.Search.Trim();
            query = query.Where(a =>
                (a.Donor != null && (
                    EF.Functions.ILike(a.Donor.FullName, $"%{kw}%") ||
                    EF.Functions.ILike(a.Donor.CitizenId, $"%{kw}%") ||
                    EF.Functions.ILike(a.Donor.PhoneNumber, $"%{kw}%")
                )) ||
                EF.Functions.ILike(a.QrCodeToken, $"%{kw}%"));
        }

        var totalCount = await query.CountAsync();

        var entities = await query
            .OrderBy(a => a.CheckedInAt ?? a.CreatedAt)
            .ThenBy(a => a.AppointmentId)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        var items = entities.Select(a => a.ToQueueItemDto()).ToList();

        return new PagedResult<SurveyQueueItemDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = filter.Page,
            PageSize = filter.PageSize
        };
    }

    public async Task<SurveyDetailDto> GetSurveyByAppointmentIdAsync(Guid appointmentId)
    {
        if (appointmentId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "ID lịch hẹn không hợp lệ.");
        }

        var appointment = await _context.DonationAppointments
            .AsNoTracking()
            .Include(a => a.Donor)
            .Include(a => a.CampaignSlot)
                .ThenInclude(s => s!.Campaign)
            .Include(a => a.PreScreeningSurvey)
                .ThenInclude(s => s!.Doctor)
            .Include(a => a.DonationSession)
            .FirstOrDefaultAsync(a => a.AppointmentId == appointmentId);

        if (appointment == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy lịch hẹn với ID {appointmentId}.");
        }

        return appointment.ToSurveyDetailDto();
    }

    public async Task<SubmitOnlineSurveyResponse> SubmitOnlineSurveyAsync(SubmitOnlineSurveyRequest request)
    {
        if (request.AppointmentId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "ID lịch hẹn không hợp lệ.");
        }

        if (request.SurveyAnswers.ValueKind != JsonValueKind.Object)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Dữ liệu câu trả lời khảo sát phải là một JSON object hợp lệ.");
        }

        var appointment = await _context.DonationAppointments
            .Include(a => a.PreScreeningSurvey)
            .FirstOrDefaultAsync(a => a.AppointmentId == request.AppointmentId);

        if (appointment == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy lịch hẹn với ID {request.AppointmentId}.");
        }

        if (appointment.Status == AppointmentStatus.CANCELLED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Lịch hẹn này đã bị hủy, không thể nộp bảng khảo sát.");
        }

        var today = VietnamClock.CurrentVietnamToday();
        if (appointment.AppointmentDate < today)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Lịch hẹn đã quá hạn khám, không thể nộp bảng khảo sát.");
        }

        if (appointment.PreScreeningSurvey != null &&
            appointment.PreScreeningSurvey.ScreeningStatus != ScreeningStatus.PENDING)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Lịch hẹn này đã hoàn tất khám sàng lọc, không thể nộp lại bảng khảo sát trực tuyến.");
        }

        var (riskScore, hasRisk) = CalculateSurveyRisk(request.SurveyAnswers);
        var now = DateTime.UtcNow;

        PreScreeningSurvey survey;
        if (appointment.PreScreeningSurvey == null)
        {
            survey = new PreScreeningSurvey
            {
                AppointmentId = appointment.AppointmentId,
                SurveyAnswers = request.SurveyAnswers.GetRawText(),
                RiskScore = riskScore,
                HasRisk = hasRisk,
                SurveySubmittedAt = now,
                ScreeningStatus = ScreeningStatus.PENDING
            };
            _context.PreScreeningSurveys.Add(survey);
        }
        else
        {
            survey = appointment.PreScreeningSurvey;
            survey.SurveyAnswers = request.SurveyAnswers.GetRawText();
            survey.RiskScore = riskScore;
            survey.HasRisk = hasRisk;
            survey.SurveySubmittedAt = now;
            survey.ScreeningStatus = ScreeningStatus.PENDING;
        }

        await _context.SaveChangesAsync();

        return new SubmitOnlineSurveyResponse
        {
            SurveyId = survey.SurveyId,
            AppointmentId = appointment.AppointmentId,
            HasRisk = hasRisk,
            RiskScore = riskScore,
            SubmittedAt = now,
            Message = "Nộp bảng khảo sát sức khỏe thành công"
        };
    }

    public async Task<ClinicalScreeningResponse> UpdateClinicalScreeningAsync(
        Guid appointmentId,
        UpdateClinicalScreeningRequest request,
        Guid doctorId)
    {
        if (appointmentId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "ID lịch hẹn không hợp lệ.");
        }

        if (doctorId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status401Unauthorized, "Không tìm thấy thông tin Bác sĩ thực hiện khám.");
        }

        if (request.ScreeningStatus == ScreeningStatus.PENDING)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Kết luận sàng lọc phải là Đạt tiêu chuẩn (QUALIFIED), Tạm hoãn (DEFERRED) hoặc Không đạt (UNQUALIFIED).");
        }

        if (request.ScreeningStatus != ScreeningStatus.QUALIFIED && string.IsNullOrWhiteSpace(request.DeferralReason))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Bắt buộc phải nhập lý do (deferralReason) khi kết luận Tạm hoãn hoặc Không đạt.");
        }

        bool hasSubmittedSurveyInRequest = request.SurveyAnswers.HasValue &&
            request.SurveyAnswers.Value.ValueKind != JsonValueKind.Null &&
            request.SurveyAnswers.Value.ValueKind != JsonValueKind.Undefined;

        if (hasSubmittedSurveyInRequest)
        {
            if (request.SurveyAnswers!.Value.ValueKind != JsonValueKind.Object)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, "Dữ liệu bảng hỏi khảo sát (surveyAnswers) phải là một JSON object hợp lệ.");
            }

            ValidateCompleteSurveyAnswers(request.SurveyAnswers.Value);
        }

        var appointment = await _context.DonationAppointments
            .Include(a => a.Donor)
            .Include(a => a.PreScreeningSurvey)
            .Include(a => a.DonationSession)
                .ThenInclude(ds => ds!.BloodBags)
            .FirstOrDefaultAsync(a => a.AppointmentId == appointmentId);

        if (appointment == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy lịch hẹn với ID {appointmentId}.");
        }

        if (appointment.Status == AppointmentStatus.CANCELLED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Lịch hẹn này đã bị hủy, không thể thực hiện khám sàng lọc.");
        }

        if (appointment.Status != AppointmentStatus.CHECKED_IN)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Người hiến chưa hoàn tất thủ tục tiếp nhận (Check-in), chưa thể khám sàng lọc.");
        }

        if (appointment.PreScreeningSurvey != null &&
            appointment.PreScreeningSurvey.ScreeningStatus != ScreeningStatus.PENDING)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Hồ sơ này đã được kết luận khám sàng lọc ({appointment.PreScreeningSurvey.ScreeningStatus}), không thể chỉnh sửa lại.");
        }

        if (appointment.DonationSession != null)
        {
            if (appointment.DonationSession.Status == SessionStatus.COMPLETED)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, "Phiên hiến máu đã hoàn thành, không thể sửa kết luận khám sàng lọc.");
            }

            if (appointment.DonationSession.Status == SessionStatus.ABORTED)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, "Phiên hiến máu đã bị hủy do sự cố (ABORTED), không thể sửa hoặc mở lại kết luận khám sàng lọc.");
            }

            if (appointment.DonationSession.BloodBags.Any())
            {
                throw new HttpException(StatusCodes.Status400BadRequest, "Phiên lấy máu đã phát sinh túi máu, không thể thay đổi kết luận khám sàng lọc.");
            }
        }

        var existingSurveyAnswers = appointment.PreScreeningSurvey?.SurveyAnswers;
        if (!hasSubmittedSurveyInRequest &&
            (string.IsNullOrWhiteSpace(existingSurveyAnswers) || existingSurveyAnswers == "{}"))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Người hiến chưa có thông tin bảng hỏi tiền sử sức khỏe. Vui lòng gửi kèm surveyAnswers đối với khách vãng lai.");
        }

        var donor = appointment.Donor;
        BloodType? finalBloodType = null;
        RhFactor? finalRh = null;

        if (request.ScreeningStatus == ScreeningStatus.QUALIFIED)
        {
            if (donor == null)
            {
                throw new HttpException(StatusCodes.Status404NotFound, "Không tìm thấy hồ sơ người hiến máu.");
            }

            var targetDate = appointment.AppointmentDate != default
                ? appointment.AppointmentDate
                : DateOnly.FromDateTime(DateTime.UtcNow);
            DonorEligibilityValidator.ValidateDonorEligibility(donor, targetDate);

            ValidateQualifiedSurveyRisk(hasSubmittedSurveyInRequest ? request.SurveyAnswers!.Value : null, existingSurveyAnswers);
            ValidateQualifiedClinicalMetrics(request, donor);

            // Ưu tiên giá trị bác sĩ vừa nhập, nếu không gửi thì dùng nhóm máu đã có trong hồ sơ.
            finalBloodType = request.BloodType ?? donor.BloodType;
            finalRh = request.RhFactor ?? donor.RhFactor;

            if (finalBloodType is null || finalRh is null)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, "Bắt buộc phải xác định nhóm máu (ABO và Rh) của người hiến khi kết luận Đạt tiêu chuẩn.");
            }
        }

        var now = DateTime.UtcNow;

        var isNewSurvey = appointment.PreScreeningSurvey == null;
        var oldScreeningStatus = appointment.PreScreeningSurvey?.ScreeningStatus;

        if (appointment.PreScreeningSurvey == null)
        {
            appointment.PreScreeningSurvey = new PreScreeningSurvey
            {
                AppointmentId = appointment.AppointmentId,
                SurveyAnswers = "{}",
                ScreeningStatus = ScreeningStatus.PENDING
            };
            _context.PreScreeningSurveys.Add(appointment.PreScreeningSurvey);
        }

        var survey = appointment.PreScreeningSurvey;

        if (hasSubmittedSurveyInRequest)
        {
            var (riskScore, hasRisk) = CalculateSurveyRisk(request.SurveyAnswers!.Value);

            survey.SurveyAnswers = request.SurveyAnswers.Value.GetRawText();
            survey.RiskScore = riskScore;
            survey.HasRisk = hasRisk;
            survey.SurveySubmittedAt ??= now;
        }

        survey.DoctorId = doctorId;
        survey.WeightKg = request.WeightKg;
        survey.SystolicBloodPressure = request.SystolicBloodPressure;
        survey.DiastolicBloodPressure = request.DiastolicBloodPressure;
        survey.Pulse = request.Pulse;
        survey.HemoglobinLevel = request.HemoglobinLevel;
        survey.BodyTemp = request.BodyTemp;
        survey.RapidHbsAgNegative = request.RapidHbsAgNegative;
        survey.ClinicalNotes = request.ClinicalNotes;
        survey.ScreeningStatus = request.ScreeningStatus;
        survey.DeferralReason = request.ScreeningStatus == ScreeningStatus.QUALIFIED ? null : request.DeferralReason;
        survey.TargetVolumeMl = request.ScreeningStatus == ScreeningStatus.QUALIFIED ? request.TargetVolumeMl : null;
        survey.ScreenedAt = now;

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var clientIp = _auditContext?.GetClientIpAddress();

        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "pre_screening_surveys",
            survey.SurveyId,
            isNewSurvey ? ActionType.INSERT : ActionType.STATUS_CHANGE,
            isNewSurvey
                ? null
                : new
                {
                    screeningStatus = oldScreeningStatus?.ToString()
                },
            new
            {
                appointmentId = appointment.AppointmentId,
                donorId = donor?.DonorId,
                screeningStatus = survey.ScreeningStatus.ToString(),
                targetVolumeMl = survey.TargetVolumeMl?.ToString(),
                deferralReason = survey.DeferralReason,
                weightKg = survey.WeightKg,
                hemoglobinLevel = survey.HemoglobinLevel,
                rapidHbsAgNegative = survey.RapidHbsAgNegative,
                doctorId
            },
            doctorId,
            $"Bác sĩ ghi nhận kết luận khám sàng lọc: {survey.ScreeningStatus}" +
                (string.IsNullOrWhiteSpace(survey.DeferralReason) ? string.Empty : $" — Lý do: {survey.DeferralReason}"),
            clientIp,
            now));

        if (donor != null && finalBloodType.HasValue && finalRh.HasValue &&
            (donor.BloodType != finalBloodType || donor.RhFactor != finalRh))
        {
            var hadBefore = donor.BloodType.HasValue || donor.RhFactor.HasValue;

            _context.AuditLogs.Add(new AuditLog
            {
                TableName = "donors",
                RecordId = donor.DonorId,
                ActionType = ActionType.UPDATE,
                OldState = JsonSerializer.Serialize(new
                {
                    bloodType = donor.BloodType?.ToString(),
                    rhFactor = donor.RhFactor?.ToString()
                }),
                NewState = JsonSerializer.Serialize(new
                {
                    bloodType = finalBloodType.Value.ToString(),
                    rhFactor = finalRh.Value.ToString()
                }),
                PerformedBy = doctorId,
                ChangeReason = hadBefore
                    ? "Bác sĩ hiệu chỉnh nhóm máu của người hiến tại bước khám sàng lọc."
                    : "Bác sĩ xác nhận nhóm máu của người hiến tại bước khám sàng lọc.",
                CreatedAt = now
            });

            donor.BloodType = finalBloodType;
            donor.RhFactor = finalRh;
        }

        DonationSession? session = appointment.DonationSession;

        if (request.ScreeningStatus == ScreeningStatus.QUALIFIED)
        {
            if (session == null)
            {
                session = new DonationSession
                {
                    AppointmentId = appointment.AppointmentId,
                    TargetVolumeMl = request.TargetVolumeMl!.Value,
                    Status = SessionStatus.WAITING_COLLECTION,
                    CreatedAt = now
                };
                _context.DonationSessions.Add(session);
            }
            else
            {
                session.TargetVolumeMl = request.TargetVolumeMl!.Value;
                session.Status = SessionStatus.WAITING_COLLECTION;
            }
        }
        else
        {
            if (session != null &&
                session.Status == SessionStatus.WAITING_COLLECTION &&
                !session.BloodBags.Any())
            {
                _context.DonationSessions.Remove(session);
                session = null;
            }
        }

        try
        {
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException)
        {
            throw new HttpException(
                StatusCodes.Status409Conflict,
                "Hồ sơ khám sàng lọc đã được cập nhật đồng thời bởi yêu cầu khác. Vui lòng tải lại dữ liệu.");
        }

        string message = request.ScreeningStatus switch
        {
            ScreeningStatus.QUALIFIED => "Đã lưu kết quả khám. Người hiến đủ điều kiện và đã chuyển sang phòng lấy máu.",
            ScreeningStatus.DEFERRED => "Đã lưu kết quả khám. Người hiến thuộc diện tạm hoãn hiến máu.",
            ScreeningStatus.UNQUALIFIED => "Đã lưu kết quả khám. Người hiến không đạt tiêu chuẩn hiến máu.",
            _ => "Đã lưu kết quả khám sàng lọc thành công."
        };

        return new ClinicalScreeningResponse
        {
            AppointmentId = appointment.AppointmentId,
            ScreeningStatus = request.ScreeningStatus.ToString(),
            SessionId = session?.SessionId,
            SessionStatus = session != null ? session.Status.ToString() : null,
            TargetVolumeMl = request.ScreeningStatus == ScreeningStatus.QUALIFIED ? request.TargetVolumeMl?.ToString() : null,
            ScreenedAt = now,
            Message = message
        };
    }

    private static void ValidateCompleteSurveyAnswers(JsonElement answers)
    {
        foreach (var key in SurveyQuestionCatalog.Keys)
        {
            if (!answers.TryGetProperty(key, out var val) ||
                (val.ValueKind != JsonValueKind.True && val.ValueKind != JsonValueKind.False))
            {
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    "Bảng hỏi khảo sát chưa đầy đủ. Vui lòng hỏi và chọn đầy đủ đáp án (Có/Không) cho tất cả 9 câu hỏi.");
            }
        }
    }

    private static void ValidateQualifiedSurveyRisk(JsonElement? requestAnswers, string? existingAnswersJson)
    {
        if (requestAnswers.HasValue)
        {
            CheckHardStopQuestions(requestAnswers.Value);
            return;
        }

        if (!string.IsNullOrWhiteSpace(existingAnswersJson) && existingAnswersJson != "{}")
        {
            try
            {
                using var doc = JsonDocument.Parse(existingAnswersJson);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    CheckHardStopQuestions(doc.RootElement);
                }
            }
            catch (JsonException)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, "Dữ liệu bảng hỏi khảo sát trong hồ sơ không hợp lệ.");
            }
        }
    }

    private static void CheckHardStopQuestions(JsonElement answers)
    {
        if (IsTrueAnswer(answers, "q7_infectious_risk"))
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                "Người hiến có yếu tố nguy cơ lây nhiễm HIV/Viêm gan B/C (Câu 7 = Có), không thể kết luận Đạt tiêu chuẩn (QUALIFIED).");
        }

        if (IsTrueAnswer(answers, "q9_female_specific"))
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                "Người hiến đang mang thai, nuôi con dưới 12 tháng tuổi hoặc trong kỳ kinh nguyệt (Câu 9 = Có), không thể kết luận Đạt tiêu chuẩn (QUALIFIED).");
        }
    }

    private static bool IsTrueAnswer(JsonElement answers, string key)
    {
        if (!answers.TryGetProperty(key, out var val))
        {
            return false;
        }

        return val.ValueKind == JsonValueKind.True ||
               (val.ValueKind == JsonValueKind.String && bool.TryParse(val.GetString(), out var parsed) && parsed);
    }

    private static void ValidateQualifiedClinicalMetrics(UpdateClinicalScreeningRequest request, Donor donor)
    {
        if (!request.WeightKg.HasValue ||
            !request.SystolicBloodPressure.HasValue ||
            !request.DiastolicBloodPressure.HasValue ||
            !request.Pulse.HasValue ||
            !request.HemoglobinLevel.HasValue ||
            !request.BodyTemp.HasValue)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                "Bắt buộc nhập đầy đủ 6 chỉ số lâm sàng (Cân nặng, Huyết áp tâm thu/tâm trương, Mạch, Hemoglobin, Thân nhiệt) khi kết luận Đạt tiêu chuẩn.");
        }

        if (request.RapidHbsAgNegative != true)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Người hiến có kết quả xét nghiệm nhanh HBsAg dương tính hoặc chưa có kết quả, không đủ điều kiện hiến máu.");
        }

        if (!request.TargetVolumeMl.HasValue)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Bắt buộc phải chỉ định lượng máu hiến (targetVolumeMl) khi kết luận Đạt tiêu chuẩn.");
        }

        var isFemale = IsFemaleGender(donor.Gender);
        var minWeight = isFemale ? 42m : 45m;
        if (request.WeightKg.Value < minWeight)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Cân nặng tối thiểu để hiến máu đối với {(isFemale ? "nữ" : "nam")} là {minWeight} kg (hiện tại {request.WeightKg.Value} kg).");
        }

        if (request.Pulse.Value < 60 || request.Pulse.Value > 90)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Nhịp mạch phải nằm trong khoảng 60 - 90 lần/phút (hiện tại {request.Pulse.Value} lần/phút).");
        }

        if (request.SystolicBloodPressure.Value < 100 || request.SystolicBloodPressure.Value > 140)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Huyết áp tâm thu phải nằm trong khoảng 100 - 140 mmHg (hiện tại {request.SystolicBloodPressure.Value} mmHg).");
        }

        if (request.DiastolicBloodPressure.Value < 60 || request.DiastolicBloodPressure.Value > 90)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Huyết áp tâm trương phải nằm trong khoảng 60 - 90 mmHg (hiện tại {request.DiastolicBloodPressure.Value} mmHg).");
        }

        if (request.SystolicBloodPressure.Value <= request.DiastolicBloodPressure.Value)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Huyết áp tâm thu ({request.SystolicBloodPressure.Value} mmHg) phải lớn hơn huyết áp tâm trương ({request.DiastolicBloodPressure.Value} mmHg).");
        }

        if (request.BodyTemp.Value < 34m || request.BodyTemp.Value > 37.5m)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Thân nhiệt phải ≤ 37.5°C để đạt tiêu chuẩn hiến máu (hiện tại {request.BodyTemp.Value}°C).");
        }

        var targetMl = request.TargetVolumeMl.Value switch
        {
            TargetVolume.VOL_250 => 250,
            TargetVolume.VOL_350 => 350,
            TargetVolume.VOL_450 => 450,
            _ => throw new HttpException(StatusCodes.Status400BadRequest, "Thể tích máu chỉ định không hợp lệ.")
        };

        var maxAllowedMl = request.WeightKg.Value * 9m;
        if (targetMl > maxAllowedMl)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Thể tích máu chỉ định ({targetMl} ml) vượt quá giới hạn an toàn ≤ 9 ml/kg (tối đa {Math.Floor(maxAllowedMl)} ml với cân nặng {request.WeightKg.Value} kg).");
        }

        if (request.HemoglobinLevel.Value < 120m)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Nồng độ Hemoglobin phải ≥ 120 g/L để đạt tiêu chuẩn hiến máu (hiện tại {request.HemoglobinLevel.Value} g/L).");
        }

        if (targetMl >= 350 && request.HemoglobinLevel.Value < 125m)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Nồng độ Hemoglobin phải ≥ 125 g/L khi chỉ định lấy từ {targetMl} ml máu trở lên (hiện tại {request.HemoglobinLevel.Value} g/L).");
        }
    }

    private static bool IsFemaleGender(string? gender)
    {
        if (string.IsNullOrWhiteSpace(gender))
        {
            return false;
        }

        var g = gender.Trim();
        return g.Equals("Nữ", StringComparison.OrdinalIgnoreCase) ||
               g.Equals("Nu", StringComparison.OrdinalIgnoreCase) ||
               g.Equals("Female", StringComparison.OrdinalIgnoreCase) ||
               g.Equals("F", StringComparison.OrdinalIgnoreCase);
    }

    private static (int RiskScore, bool HasRisk) CalculateSurveyRisk(JsonElement answers)
    {
        int riskScore = 0;
        foreach (var property in answers.EnumerateObject())
        {
            if (string.Equals(property.Name, "q1_previous_donation", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (property.Value.ValueKind == JsonValueKind.True ||
                (property.Value.ValueKind == JsonValueKind.String &&
                 bool.TryParse(property.Value.GetString(), out var boolVal) && boolVal))
            {
                riskScore++;
            }
        }

        return (riskScore, riskScore > 0);
    }
}