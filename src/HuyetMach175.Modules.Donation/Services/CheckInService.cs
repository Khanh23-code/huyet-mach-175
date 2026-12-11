using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Donation.DTOs.Appointments;
using HuyetMach175.Modules.Donation.Mappings;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace HuyetMach175.Modules.Donation.Services;

public class CheckInService : ICheckInService
{
    private readonly ApplicationDbContext _context;
    private readonly IAppointmentValidator _validator;

    public CheckInService(ApplicationDbContext context, IAppointmentValidator validator)
    {
        _context = context;
        _validator = validator;
    }

    /// <summary>Giờ Việt Nam (UTC+7), không phụ thuộc múi giờ của server.</summary>
    private static DateTime VietnamNow() => VietnamClock.ConvertUtcToVietnam(DateTime.UtcNow);

    public async Task<AppointmentDetailDto> CheckInAsync(CheckInAppointmentRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.QrCodeToken))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã token QR không được để trống.");
        }

        var token = request.QrCodeToken.Trim();
        var appointment = await _context.DonationAppointments
            .Include(a => a.Donor)
            .Include(a => a.CampaignSlot)
                .ThenInclude(s => s!.Campaign)
            .FirstOrDefaultAsync(a => a.QrCodeToken == token);

        if (appointment == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, "Không tìm thấy lịch hẹn tương ứng với mã QR này.");
        }

        if (appointment.Status == AppointmentStatus.CHECKED_IN)
        {
            var checkInTime = appointment.CheckedInAt.HasValue
                ? appointment.CheckedInAt.Value.ToLocalTime().ToString("HH:mm dd/MM/yyyy")
                : "trước đó";
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Lịch hẹn này đã được check-in vào lúc {checkInTime}.");
        }

        if (appointment.Status == AppointmentStatus.CANCELLED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Lịch hẹn này đã bị hủy, không thể tiếp nhận check-in.");
        }

        if (appointment.Status == AppointmentStatus.NO_SHOW)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Lịch hẹn này đã bị đánh dấu vắng mặt (NO_SHOW), không thể tiếp nhận check-in.");
        }

        if (appointment.Status != AppointmentStatus.BOOKED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Trạng thái lịch hẹn không hợp lệ để check-in (Trạng thái hiện tại: {appointment.Status}).");
        }

        // Lịch hẹn phải thuộc đúng đợt hiến máu đang làm việc (nếu truyền campaignId)
        if (request.CampaignId.HasValue)
        {
            var slot = appointment.CampaignSlot;
            if (slot == null || slot.CampaignId != request.CampaignId.Value)
            {
                var other = slot?.Campaign != null ? $" (lịch hẹn thuộc đợt \"{slot.Campaign.CampaignName}\")" : string.Empty;
                throw new HttpException(StatusCodes.Status400BadRequest,
                    $"Lịch hẹn này không thuộc đợt hiến máu #{request.CampaignId.Value} đang làm việc{other}.");
            }
        }

        // Luôn kiểm tra trạng thái chiến dịch nếu lịch hẹn thuộc một đợt hiến máu
        if (appointment.CampaignSlot != null)
        {
            var campaign = appointment.CampaignSlot.Campaign;
            if (campaign == null ||
                (campaign.Status != CampaignStatus.APPROVED && campaign.Status != CampaignStatus.IN_PROGRESS))
            {
                throw new HttpException(StatusCodes.Status400BadRequest,
                    "Đợt hiến máu hiện không ở trạng thái mở tiếp nhận (cần APPROVED hoặc IN_PROGRESS).");
            }
        }

        // Chỉ check-in lịch hẹn của hôm nay
        var today = DateOnly.FromDateTime(VietnamNow());
        if (appointment.AppointmentDate != today)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Lịch hẹn này dành cho ngày {appointment.AppointmentDate:dd/MM/yyyy}, không phải hôm nay ({today:dd/MM/yyyy}).");
        }

        var donor = appointment.Donor ?? await _validator.ValidateDonorAsync(appointment.DonorId);
        _validator.ValidateEligibility(donor, today);

        var hasOtherCheckedInToday = await _context.DonationAppointments
            .AnyAsync(a => a.DonorId == appointment.DonorId &&
                           a.AppointmentDate == today &&
                           a.AppointmentId != appointment.AppointmentId &&
                           a.Status == AppointmentStatus.CHECKED_IN);
        if (hasOtherCheckedInToday)
        {
            throw new HttpException(StatusCodes.Status409Conflict,
                "Người hiến này đã được tiếp nhận (CHECKED_IN) ở một lịch hẹn khác trong ngày hôm nay.");
        }

        appointment.Status = AppointmentStatus.CHECKED_IN;
        appointment.CheckedInAt = DateTime.UtcNow;

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (PostgresExceptionHelper.IsUniqueViolation(ex, "uq_active_appointment_per_day"))
        {
            throw new HttpException(StatusCodes.Status409Conflict,
                "Người hiến này đã có lịch hẹn đang hoạt động (BOOKED/CHECKED_IN) trong ngày hôm nay.");
        }

        var updated = await _context.DonationAppointments
            .AsNoTracking()
            .Include(a => a.Donor)
            .Include(a => a.CampaignSlot)
                .ThenInclude(s => s!.Campaign)
            .Include(a => a.PreScreeningSurvey)
            .FirstAsync(a => a.AppointmentId == appointment.AppointmentId);

        return updated.ToDetailDto();
    }

    public async Task<AppointmentDetailDto> CreateWalkInAsync(CreateWalkInAppointmentRequest request)
    {
        var donor = await _validator.ValidateDonorAsync(request.DonorId);
        var today = DateOnly.FromDateTime(VietnamNow());

        var slotId = request.SlotId ?? await ResolveSlotForCampaignAsync(request.CampaignId);
        var slot = await _validator.ValidateSlotAsync(slotId, today);

        if (request.CampaignId.HasValue && slot != null && slot.CampaignId != request.CampaignId.Value)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Khung giờ #{slot.SlotId} không thuộc đợt hiến máu #{request.CampaignId.Value} đang làm việc.");
        }

        _validator.ValidateEligibility(donor, today);

        var existingBooked = await _context.DonationAppointments
            .Include(a => a.CampaignSlot)
            .FirstOrDefaultAsync(a => a.DonorId == request.DonorId &&
                                       a.AppointmentDate == today &&
                                       a.Status == AppointmentStatus.BOOKED);
        if (existingBooked != null)
        {
            var slotText = existingBooked.CampaignSlot != null
                ? $"{existingBooked.CampaignSlot.StartTime:HH\\:mm}-{existingBooked.CampaignSlot.EndTime:HH\\:mm}"
                : $"Slot #{existingBooked.SlotId}";
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Người hiến đã có lịch hẹn đặt trước trong ngày hôm nay (Mã lịch hẹn: #{existingBooked.AppointmentId}, khung giờ: {slotText}). Vui lòng thực hiện Check-in thay vì tạo tiếp nhận vãng lai.");
        }

        var alreadyCheckedIn = await _context.DonationAppointments
            .AnyAsync(a => a.DonorId == request.DonorId &&
                           a.AppointmentDate == today &&
                           a.Status == AppointmentStatus.CHECKED_IN);
        if (alreadyCheckedIn)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                "Người hiến này đã được tiếp nhận (CHECKED_IN) trong ngày hôm nay.");
        }

        var nowUtc = DateTime.UtcNow;
        var appointment = new DonationAppointment
        {
            DonorId = request.DonorId,
            SlotId = slotId,
            AppointmentDate = today,
            QrCodeToken = $"HM175-{Guid.NewGuid():N}",
            Status = AppointmentStatus.CHECKED_IN,
            IsWalkIn = true,
            CheckedInAt = nowUtc,
            CreatedAt = nowUtc
        };

        _context.DonationAppointments.Add(appointment);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (PostgresExceptionHelper.IsUniqueViolation(ex, "uq_active_appointment_per_day"))
        {
            throw new HttpException(StatusCodes.Status409Conflict,
                "Người hiến này đã có lịch hẹn đang hoạt động (BOOKED/CHECKED_IN) trong ngày hôm nay.");
        }

        var created = await _context.DonationAppointments
            .AsNoTracking()
            .Include(a => a.Donor)
            .Include(a => a.CampaignSlot)
                .ThenInclude(s => s!.Campaign)
            .Include(a => a.PreScreeningSurvey)
            .FirstAsync(a => a.AppointmentId == appointment.AppointmentId);

        return created.ToDetailDto();
    }

    /// <summary>
    /// Chọn khung giờ của đợt để gắn walk-in: khung đang diễn ra, nếu không có thì khung sắp tới, sau cùng là khung muộn nhất.
    /// </summary>
    private async Task<Guid?> ResolveSlotForCampaignAsync(Guid? campaignId)
    {
        if (!campaignId.HasValue) return null;

        var slots = await _context.DonationCampaignSlots
            .AsNoTracking()
            .Where(s => s.CampaignId == campaignId.Value)
            .OrderBy(s => s.StartTime)
            .ToListAsync();

        if (slots.Count == 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Đợt hiến máu #{campaignId.Value} chưa có khung giờ nào hoặc không tồn tại, không thể tiếp nhận vãng lai.");
        }

        var now = TimeOnly.FromDateTime(VietnamNow());
        var chosen = slots.FirstOrDefault(s => s.StartTime <= now && now <= s.EndTime)
                     ?? slots.FirstOrDefault(s => s.StartTime > now)
                     ?? slots[^1];

        return chosen.SlotId;
    }
}