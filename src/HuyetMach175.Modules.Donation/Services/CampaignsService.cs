using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Donation.DTOs.Campaigns;
using HuyetMach175.Modules.Donation.DTOs.Common;
using HuyetMach175.Modules.Donation.Mappings;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace HuyetMach175.Modules.Donation.Services;

public class CampaignsService : ICampaignsService
{
    private readonly ApplicationDbContext _context;
    private readonly ICampaignValidator _validator;
    private readonly IAuditContextAccessor? _auditContext;

    public CampaignsService(
        ApplicationDbContext context,
        ICampaignValidator validator,
        IAuditContextAccessor? auditContext = null)
    {
        _context = context;
        _validator = validator;
        _auditContext = auditContext;
    }

    public async Task<PagedResult<CampaignListItemDto>> GetCampaignsAsync(CampaignFilterDto filter, Guid? createdBy = null)
    {
        filter.Validate();

        var query = _context.DonationCampaigns
            .AsNoTracking()
            .ApplyFilter(filter, createdBy);

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderByDescending(c => c.CreatedAt)
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(CampaignMappings.ProjectToListItem)
            .ToListAsync();

        return new PagedResult<CampaignListItemDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = filter.PageNumber,
            PageSize = filter.PageSize
        };
    }

    public Task<PagedResult<CampaignListItemDto>> GetMyCampaignsAsync(CampaignFilterDto filter, Guid userId)
    {
        if (userId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status401Unauthorized, "Người dùng không hợp lệ.");
        }

        return GetCampaignsAsync(filter, createdBy: userId);
    }

    public async Task<CampaignDetailDto> GetCampaignByIdAsync(Guid id)
    {
        ValidateId(id);

        var campaign = await _context.DonationCampaigns
            .AsNoTracking()
            .Include(c => c.CreatedByUser)
            .Include(c => c.ApprovedByUser)
            .Include(c => c.CancelledByUser)
            .Include(c => c.Slots)
                .ThenInclude(s => s.Appointments)
                    .ThenInclude(a => a.DonationSession)
            .FirstOrDefaultAsync(c => c.CampaignId == id);

        if (campaign == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy đợt hiến máu với mã #{id}.");
        }

        return campaign.ToDetailDto();
    }

    public async Task<CampaignSummaryDto> GetCampaignSummaryAsync(Guid id)
    {
        ValidateId(id);

        var campaign = await _context.DonationCampaigns
            .AsNoTracking()
            .Include(c => c.CreatedByUser)
            .Include(c => c.Slots)
            .FirstOrDefaultAsync(c => c.CampaignId == id);

        if (campaign == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy đợt hiến máu với mã #{id}.");
        }

        _validator.ValidateSummarizable(campaign);

        var appointments = await _context.DonationAppointments
            .AsNoTracking()
            .Include(a => a.Donor)
            .Include(a => a.PreScreeningSurvey)
            .Include(a => a.DonationSession)
            .Include(a => a.CampaignSlot)
            .Where(a => a.CampaignSlot != null && a.CampaignSlot.CampaignId == id)
            .ToListAsync();

        return CampaignSummaryCalculator.CalculateSummary(campaign, appointments);
    }

    public async Task<CampaignDetailDto> CreateCampaignAsync(CreateCampaignRequest request, Guid userId)
    {
        _validator.ValidateDates(request.StartDate, request.EndDate, isNew: true);
        _validator.ValidateTargetDonations(request.TargetDonations);
        _validator.ValidateMaxCapacity(request.TargetDonations, request.MaxCapacity);
        var normalizedOperatingDays = _validator.ValidateAndNormalizeOperatingDays(request.CampaignType, request.OperatingDays);
        _validator.ValidateSlots(request.Slots);

        await EnsureActiveUserAsync(userId, "Người dùng không hợp lệ hoặc đã bị vô hiệu hóa.");

        var campaign = new DonationCampaign
        {
            CampaignName = request.CampaignName.Trim(),
            Description = request.Description?.Trim(),
            LocationName = request.LocationName.Trim(),
            CampaignType = request.CampaignType,
            OperatingDays = normalizedOperatingDays,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            TargetDonations = request.TargetDonations,
            MaxCapacity = request.MaxCapacity,
            RequireRapidHbsAg = request.RequireRapidHbsAg,
            Status = CampaignStatus.DRAFT,
            CreatedBy = userId,
            CreatedAt = DateTime.UtcNow
        };

        foreach (var slot in request.Slots)
        {
            campaign.Slots.Add(new DonationCampaignSlot
            {
                StartTime = slot.StartTime,
                EndTime = slot.EndTime,
                Capacity = slot.Capacity
            });
        }

        _context.DonationCampaigns.Add(campaign);
        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "donation_campaigns",
            campaign.CampaignId,
            ActionType.INSERT,
            null,
            new
            {
                campaignName = campaign.CampaignName,
                locationName = campaign.LocationName,
                campaignType = campaign.CampaignType.ToString(),
                startDate = campaign.StartDate,
                endDate = campaign.EndDate,
                targetDonations = campaign.TargetDonations,
                maxCapacity = campaign.MaxCapacity,
                status = campaign.Status.ToString(),
                slotCount = campaign.Slots.Count
            },
            userId,
            $"Tạo đợt hiến máu '{campaign.CampaignName}' ({campaign.StartDate:dd/MM/yyyy} - {campaign.EndDate:dd/MM/yyyy}).",
            _auditContext?.GetClientIpAddress(),
            campaign.CreatedAt));

        await _context.SaveChangesAsync();

        return await GetCampaignByIdAsync(campaign.CampaignId);
    }

    public async Task<CampaignDetailDto> UpdateCampaignAsync(Guid id, UpdateCampaignRequest request)
    {
        ValidateId(id);

        var campaign = await _context.DonationCampaigns
            .Include(c => c.Slots)
                .ThenInclude(s => s.Appointments)
            .FirstOrDefaultAsync(c => c.CampaignId == id);

        if (campaign == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy đợt hiến máu với mã #{id}.");
        }

        _validator.ValidateEditable(campaign);
        _validator.ValidateDates(request.StartDate, request.EndDate, isNew: false);
        _validator.ValidateTargetDonations(request.TargetDonations);
        _validator.ValidateMaxCapacity(request.TargetDonations, request.MaxCapacity);
        var normalizedOperatingDays = _validator.ValidateAndNormalizeOperatingDays(request.CampaignType, request.OperatingDays);
        _validator.ValidateSlots(request.Slots);

        var oldCampaignState = new
        {
            campaignName = campaign.CampaignName,
            locationName = campaign.LocationName,
            campaignType = campaign.CampaignType.ToString(),
            startDate = campaign.StartDate,
            endDate = campaign.EndDate,
            targetDonations = campaign.TargetDonations,
            maxCapacity = campaign.MaxCapacity,
            slotCount = campaign.Slots.Count
        };

        campaign.CampaignName = request.CampaignName.Trim();
        campaign.Description = request.Description?.Trim();
        campaign.LocationName = request.LocationName.Trim();
        campaign.CampaignType = request.CampaignType;
        campaign.OperatingDays = normalizedOperatingDays;
        campaign.StartDate = request.StartDate;
        campaign.EndDate = request.EndDate;
        campaign.TargetDonations = request.TargetDonations;
        campaign.MaxCapacity = request.MaxCapacity;
        campaign.RequireRapidHbsAg = request.RequireRapidHbsAg;

        var incomingByTime = request.Slots.ToDictionary(s => (s.StartTime, s.EndTime));
        var slotsWithAppointments = campaign.Slots.Where(s => s.Appointments.Any()).ToList();

        foreach (var existing in slotsWithAppointments)
        {
            if (!incomingByTime.ContainsKey((existing.StartTime, existing.EndTime)))
            {
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    $"Không thể xóa hoặc thay đổi giờ của khung giờ {existing.StartTime:HH\\:mm}-{existing.EndTime:HH\\:mm} vì đã có lịch hẹn đăng ký.");
            }
        }

        var keptKeys = new HashSet<(TimeOnly StartTime, TimeOnly EndTime)>();
        var toRemove = new List<DonationCampaignSlot>();

        foreach (var existing in campaign.Slots)
        {
            var key = (existing.StartTime, existing.EndTime);
            if (existing.Appointments.Any() && incomingByTime.TryGetValue(key, out var updated))
            {
                existing.Capacity = updated.Capacity;
                keptKeys.Add(key);
            }
            else
            {
                toRemove.Add(existing);
            }
        }

        if (toRemove.Count > 0)
        {
            _context.DonationCampaignSlots.RemoveRange(toRemove);
        }

        foreach (var slot in request.Slots)
        {
            if (keptKeys.Contains((slot.StartTime, slot.EndTime)))
            {
                continue;
            }

            campaign.Slots.Add(new DonationCampaignSlot
            {
                CampaignId = campaign.CampaignId,
                StartTime = slot.StartTime,
                EndTime = slot.EndTime,
                Capacity = slot.Capacity
            });
        }

        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "donation_campaigns",
            campaign.CampaignId,
            ActionType.UPDATE,
            oldCampaignState,
            new
            {
                campaignName = campaign.CampaignName,
                locationName = campaign.LocationName,
                campaignType = campaign.CampaignType.ToString(),
                startDate = campaign.StartDate,
                endDate = campaign.EndDate,
                targetDonations = campaign.TargetDonations,
                maxCapacity = campaign.MaxCapacity,
                slotCount = request.Slots.Count
            },
            _auditContext?.GetCurrentUserId(),
            $"Cập nhật thông tin đợt hiến máu '{campaign.CampaignName}'.",
            _auditContext?.GetClientIpAddress()));

        await _context.SaveChangesAsync();

        return await GetCampaignByIdAsync(campaign.CampaignId);
    }

    public async Task<CampaignDetailDto> SubmitForApprovalAsync(Guid id)
    {
        var campaign = await FindCampaignAsync(id);

        _validator.ValidateSubmittable(campaign);

        var oldStatus = campaign.Status;
        campaign.Status = CampaignStatus.PENDING_APPROVAL;
        campaign.RejectionReason = null;

        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "donation_campaigns",
            campaign.CampaignId,
            ActionType.STATUS_CHANGE,
            new { status = oldStatus.ToString() },
            new { status = campaign.Status.ToString() },
            _auditContext?.GetCurrentUserId(),
            $"Gửi duyệt đợt hiến máu '{campaign.CampaignName}'.",
            _auditContext?.GetClientIpAddress()));

        await _context.SaveChangesAsync();

        return await GetCampaignByIdAsync(campaign.CampaignId);
    }

    public async Task<CampaignDetailDto> ApproveCampaignAsync(Guid id, ApproveCampaignRequest request, Guid userId)
    {
        var campaign = await FindCampaignAsync(id);

        _validator.ValidateApprovable(campaign, request.IsApproved, request.RejectionReason);
        await EnsureActiveUserAsync(userId, "Người duyệt không hợp lệ hoặc đã bị vô hiệu hóa.");

        if (campaign.CreatedBy == userId)
        {
            throw new HttpException(
                StatusCodes.Status403Forbidden,
                "Vi phạm nguyên tắc tách quyền phê duyệt (SoD): người tạo đợt hiến máu không được tự phê duyệt hoặc từ chối đợt hiến máu của chính mình.");
        }

        var oldStatus = campaign.Status;
        var now = DateTime.UtcNow;

        if (request.IsApproved)
        {
            campaign.Status = CampaignStatus.APPROVED;
            campaign.ApprovedBy = userId;
            campaign.ApprovedAt = now;
            campaign.RejectionReason = null;
        }
        else
        {
            campaign.Status = CampaignStatus.REJECTED;
            campaign.ApprovedBy = userId;
            campaign.ApprovedAt = now;
            campaign.RejectionReason = request.RejectionReason!.Trim();
        }

        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "donation_campaigns",
            campaign.CampaignId,
            ActionType.STATUS_CHANGE,
            new { status = oldStatus.ToString() },
            new
            {
                status = campaign.Status.ToString(),
                isApproved = request.IsApproved,
                rejectionReason = campaign.RejectionReason
            },
            userId,
            request.IsApproved
                ? $"Phê duyệt đợt hiến máu '{campaign.CampaignName}'."
                : $"Từ chối đợt hiến máu '{campaign.CampaignName}': {campaign.RejectionReason}",
            _auditContext?.GetClientIpAddress(),
            now));

        await _context.SaveChangesAsync();

        return await GetCampaignByIdAsync(campaign.CampaignId);
    }

    public async Task<CampaignDetailDto> CancelCampaignAsync(Guid id, CancelCampaignRequest request, Guid userId)
    {
        ValidateId(id);

        var campaign = await _context.DonationCampaigns
            .Include(c => c.Slots)
                .ThenInclude(s => s.Appointments)
                    .ThenInclude(a => a.DonationSession)
            .FirstOrDefaultAsync(c => c.CampaignId == id);

        if (campaign == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy đợt hiến máu với mã #{id}.");
        }

        _validator.ValidateCancellable(campaign, request.Reason);
        await EnsureActiveUserAsync(userId, "Người thực hiện không hợp lệ hoặc đã bị vô hiệu hóa.");

        var allAppointments = campaign.Slots.SelectMany(s => s.Appointments).ToList();
        if (allAppointments.Any(a => a.DonationSession != null && a.DonationSession.Status == SessionStatus.WAITING_COLLECTION))
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                "Không thể hủy đợt hiến máu khi đang có phiên lấy máu chưa hoàn tất (WAITING_COLLECTION).");
        }

        var oldStatus = campaign.Status;
        var cancelledAt = DateTime.UtcNow;
        var cancelledAppointmentCount = 0;

        foreach (var appt in allAppointments.Where(a => a.Status == AppointmentStatus.BOOKED))
        {
            appt.Status = AppointmentStatus.CANCELLED;
            cancelledAppointmentCount++;
        }

        campaign.Status = CampaignStatus.CANCELLED;
        campaign.CancelledBy = userId;
        campaign.CancelledAt = cancelledAt;
        campaign.CancellationReason = request.Reason.Trim();

        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "donation_campaigns",
            campaign.CampaignId,
            ActionType.STATUS_CHANGE,
            new { status = oldStatus.ToString() },
            new
            {
                status = campaign.Status.ToString(),
                cancellationReason = campaign.CancellationReason,
                cancelledAppointmentCount
            },
            userId,
            $"Hủy đợt hiến máu '{campaign.CampaignName}': {campaign.CancellationReason}",
            _auditContext?.GetClientIpAddress(),
            cancelledAt));

        await _context.SaveChangesAsync();

        return await GetCampaignByIdAsync(campaign.CampaignId);
    }

    public async Task<CampaignDetailDto> UpdateCampaignStatusAsync(Guid id, UpdateCampaignStatusRequest request, Guid userId)
    {
        ValidateId(id);
        await EnsureActiveUserAsync(userId, "Người thực hiện không hợp lệ hoặc đã bị vô hiệu hóa.");

        var campaign = await _context.DonationCampaigns
            .Include(c => c.Slots)
                .ThenInclude(s => s.Appointments)
                    .ThenInclude(a => a.DonationSession)
            .Include(c => c.Slots)
                .ThenInclude(s => s.Appointments)
                    .ThenInclude(a => a.PreScreeningSurvey)
            .FirstOrDefaultAsync(c => c.CampaignId == id);

        if (campaign == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy đợt hiến máu với mã #{id}.");
        }

        _validator.ValidateStatusTransition(campaign, request.Status);

        if (request.Status == CampaignStatus.COMPLETED)
        {
            var appointments = campaign.Slots.SelectMany(s => s.Appointments).ToList();
            if (appointments.Any(a => a.DonationSession != null && a.DonationSession.Status == SessionStatus.WAITING_COLLECTION))
            {
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    "Không thể hoàn tất đợt hiến máu khi vẫn còn phiên đang chờ lấy máu (WAITING_COLLECTION).");
            }

            if (appointments.Any(a =>
                a.Status == AppointmentStatus.CHECKED_IN &&
                a.DonationSession == null &&
                (a.PreScreeningSurvey == null || a.PreScreeningSurvey.ScreeningStatus == ScreeningStatus.PENDING)))
            {
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    "Không thể hoàn tất đợt hiến máu khi vẫn còn người hiến đã check-in đang chờ khám sàng lọc.");
            }
        }

        var oldStatus = campaign.Status;
        campaign.Status = request.Status;

        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "donation_campaigns",
            campaign.CampaignId,
            ActionType.STATUS_CHANGE,
            new { status = oldStatus.ToString() },
            new { status = campaign.Status.ToString() },
            userId,
            $"Chuyển trạng thái đợt hiến máu '{campaign.CampaignName}' từ {oldStatus} sang {campaign.Status}.",
            _auditContext?.GetClientIpAddress()));

        await _context.SaveChangesAsync();

        return await GetCampaignByIdAsync(campaign.CampaignId);
    }

    public async Task DeleteCampaignAsync(Guid id)
    {
        ValidateId(id);

        var campaign = await _context.DonationCampaigns
            .Include(c => c.Slots)
                .ThenInclude(s => s.Appointments)
            .FirstOrDefaultAsync(c => c.CampaignId == id);

        if (campaign == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy đợt hiến máu với mã #{id}.");
        }

        _validator.ValidateDeletable(campaign);

        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "donation_campaigns",
            campaign.CampaignId,
            ActionType.DELETE,
            new
            {
                campaignName = campaign.CampaignName,
                locationName = campaign.LocationName,
                status = campaign.Status.ToString(),
                startDate = campaign.StartDate,
                endDate = campaign.EndDate,
                slotCount = campaign.Slots.Count
            },
            new { deleted = true },
            _auditContext?.GetCurrentUserId(),
            $"Xóa đợt hiến máu '{campaign.CampaignName}'.",
            _auditContext?.GetClientIpAddress()));

        _context.DonationCampaignSlots.RemoveRange(campaign.Slots);
        _context.DonationCampaigns.Remove(campaign);
        await _context.SaveChangesAsync();
    }

    private static void ValidateId(Guid id)
    {
        if (id == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "ID đợt hiến máu không hợp lệ.");
        }
    }

    private async Task<DonationCampaign> FindCampaignAsync(Guid id)
    {
        ValidateId(id);

        var campaign = await _context.DonationCampaigns.FindAsync(id);
        if (campaign == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy đợt hiến máu với mã #{id}.");
        }

        return campaign;
    }

    private async Task EnsureActiveUserAsync(Guid userId, string errorMessage)
    {
        var user = await _context.Users.FindAsync(userId);
        if (user == null || !user.IsActive)
        {
            throw new HttpException(StatusCodes.Status401Unauthorized, errorMessage);
        }
    }
}
