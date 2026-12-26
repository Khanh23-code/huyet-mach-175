using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Donation.DTOs.Common;
using HuyetMach175.Modules.Donation.DTOs.Sessions;
using HuyetMach175.Modules.Donation.Mappings;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace HuyetMach175.Modules.Donation.Services;

public class DonationSessionsService : IDonationSessionsService
{
    public const int SlowCollectionWarningSeconds = 12 * 60;
    public const int CriticalSlowCollectionSeconds = 15 * 60;

    private readonly ApplicationDbContext _context;
    private readonly IAuditContextAccessor? _auditContext;

    public DonationSessionsService(ApplicationDbContext context, IAuditContextAccessor? auditContext = null)
    {
        _context = context;
        _auditContext = auditContext;
    }

    public async Task<PagedResult<SessionQueueItemDto>> GetSessionsAsync(SessionQueueFilterDto filter)
    {
        if (filter.PageNumber < 1)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Số trang (pageNumber) phải lớn hơn hoặc bằng 1.");
        }

        if (filter.PageSize < 1 || filter.PageSize > 100)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Kích thước trang (pageSize) phải nằm trong khoảng từ 1 đến 100.");
        }

        var targetDate = filter.Date ?? VietnamClock.CurrentVietnamToday();

        var query = _context.DonationSessions
            .AsNoTracking()
            .Include(s => s.Appointment)
                .ThenInclude(a => a!.Donor)
            .Include(s => s.Appointment)
                .ThenInclude(a => a!.CampaignSlot)
            .Include(s => s.Appointment)
                .ThenInclude(a => a!.PreScreeningSurvey)
                    .ThenInclude(sur => sur!.Doctor)
            .Where(s => s.Appointment != null && s.Appointment.AppointmentDate == targetDate);

        if (filter.CampaignId.HasValue)
        {
            query = query.Where(s =>
                s.Appointment != null &&
                s.Appointment.CampaignSlot != null &&
                s.Appointment.CampaignSlot.CampaignId == filter.CampaignId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            var statusStr = filter.Status.Trim().ToUpperInvariant();
            if (!Enum.TryParse<SessionStatus>(statusStr, true, out var status) || !Enum.IsDefined(status))
            {
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    $"Trạng thái phiên lấy máu không hợp lệ: '{filter.Status}'. Giá trị hợp lệ: WAITING_COLLECTION, COMPLETED, ABORTED.");
            }

            query = query.Where(s => s.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var kw = filter.Search.Trim();
            query = query.Where(s =>
                (s.Appointment != null && s.Appointment.Donor != null && (
                    EF.Functions.ILike(s.Appointment.Donor.FullName, $"%{kw}%") ||
                    EF.Functions.ILike(s.Appointment.Donor.CitizenId, $"%{kw}%") ||
                    EF.Functions.ILike(s.Appointment.Donor.PhoneNumber, $"%{kw}%")
                )) ||
                (s.Appointment != null && EF.Functions.ILike(s.Appointment.QrCodeToken, $"%{kw}%")));
        }

        var totalCount = await query.CountAsync();

        var entities = await query
            .OrderBy(s => s.Appointment!.PreScreeningSurvey!.ScreenedAt ?? s.CreatedAt)
            .ThenBy(s => s.SessionId)
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        var items = entities.Select(s => s.ToQueueItemDto()).ToList();

        return new PagedResult<SessionQueueItemDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = filter.PageNumber,
            PageSize = filter.PageSize
        };
    }

    public async Task<SessionDetailDto> GetSessionByIdAsync(Guid id)
    {
        if (id == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "ID phiên lấy máu không hợp lệ.");
        }

        var session = await _context.DonationSessions
            .AsNoTracking()
            .Include(s => s.Appointment)
                .ThenInclude(a => a!.Donor)
            .Include(s => s.Appointment)
                .ThenInclude(a => a!.CampaignSlot)
                    .ThenInclude(cs => cs!.Campaign)
            .Include(s => s.Appointment)
                .ThenInclude(a => a!.PreScreeningSurvey)
                    .ThenInclude(sur => sur!.Doctor)
            .Include(s => s.Phlebotomist)
            .Include(s => s.RestConfirmedByUser)
            .Include(s => s.TransportHandover)
            .Include(s => s.BloodBags)
                .ThenInclude(b => b.BagLot)
            .FirstOrDefaultAsync(s => s.SessionId == id);

        if (session == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiên lấy máu với ID {id}.");
        }

        return session.ToDetailDto();
    }

    public async Task<StartCollectionResponse> StartCollectionAsync(Guid sessionId, Guid phlebotomistId, Guid? bagLotId = null)
    {
        if (sessionId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "ID phiên lấy máu không hợp lệ.");
        }

        if (phlebotomistId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status401Unauthorized, "Không tìm thấy thông tin Kỹ thuật viên thực hiện lấy máu.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        // Khóa hàng phiên lấy máu trước khi đọc để chống sinh 2 túi gốc khi 2 request chạy đồng thời (kể cả qua mốc 00:00 UTC).
        if (_context.Database.IsRelational())
        {
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM donation_sessions WHERE session_id = {sessionId} FOR UPDATE");
        }

        var session = await _context.DonationSessions
            .Include(s => s.Appointment)
                .ThenInclude(a => a!.Donor)
            .Include(s => s.BloodBags)
                .ThenInclude(b => b.BagLot)
            .FirstOrDefaultAsync(s => s.SessionId == sessionId);

        if (session == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiên lấy máu với ID {sessionId}.");
        }

        if (session.Status != SessionStatus.WAITING_COLLECTION)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Chỉ có thể bắt đầu lấy máu khi phiên đang ở trạng thái chờ lấy máu.");
        }

        // Idempotent: túi gốc đã tạo từ lần bấm trước thì trả lại, không kiểm tra nhóm máu nữa.
        var existing = session.BloodBags
            .Where(b => b.ParentBagId == null)
            .OrderBy(b => b.BagId)
            .FirstOrDefault();
        if (existing != null)
        {
            await transaction.CommitAsync();
            return ToStartResponse(existing, session.NeedleInAt, false);
        }

        if (!bagLotId.HasValue || bagLotId.Value == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Bắt buộc chọn Lô túi lấy máu (bagLotId) trước khi bắt đầu thu gom.");
        }

        var today = VietnamClock.CurrentVietnamToday();
        var bagLot = await _context.BagLots
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.BagLotId == bagLotId.Value);

        if (bagLot == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy lô túi lấy máu #{bagLotId.Value}.");
        }

        if (!bagLot.IsActive)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Lô túi '{bagLot.LotNumber}' đang tạm ngưng sử dụng, không thể dùng để lấy máu.");
        }

        if (bagLot.ExpiryDate < today)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Lô túi '{bagLot.LotNumber}' đã hết hạn sử dụng ({bagLot.ExpiryDate:dd/MM/yyyy}), tuyệt đối không được sử dụng.");
        }

        var (bloodType, rh) = RequireBloodGroup(session.Appointment?.Donor);

        var now = DateTime.UtcNow;
        var wb = await GetOrCreateWholeBloodTypeAsync();
        var lifeDays = BagLotsService.ResolveWholeBloodLifeDays(bagLot.AnticoagulantType, wb.LifeDays);
        var bag = BuildBag(session, bloodType, rh, wb, bagLot, lifeDays, BloodBagLabel.VolumeMl(session.TargetVolumeMl), now);

        session.PhlebotomistId = phlebotomistId;
        session.NeedleInAt = now;
        _context.BloodBags.Add(bag);

        var startIp = _auditContext?.GetClientIpAddress();
        var startReason = AuditLogHelper.TruncateSafe(
            $"Bắt đầu phiên lấy máu (chọc kim) và khởi tạo túi {bag.Barcode} từ lô {bagLot.LotNumber} ({bagLot.BagType} - {bagLot.AnticoagulantType}, HSD {lifeDays} ngày, mục tiêu {bag.VolumeMl} ml).");
        var startBagAudit = AuditLogHelper.CreateAuditLog(
            "blood_bags",
            bag.BagId,
            ActionType.INSERT,
            null,
            new
            {
                barcode = bag.Barcode,
                sessionId = session.SessionId,
                status = bag.Status.ToString(),
                bloodType = bag.BloodType.ToString(),
                rhFactor = bag.RhFactor.ToString(),
                volumeMl = bag.VolumeMl,
                bagLotId = bagLot.BagLotId,
                bagLotNumber = bagLot.LotNumber,
                bagType = bagLot.BagType.ToString(),
                anticoagulantType = bagLot.AnticoagulantType.ToString(),
                needleInAt = session.NeedleInAt,
                collectedAt = bag.CollectedAt,
                expiredAt = bag.ExpiredAt
            },
            phlebotomistId,
            startReason,
            startIp,
            now);
        _context.AuditLogs.Add(startBagAudit);
        _context.BloodBagStatusLogs.Add(AuditLogHelper.CreateBagStatusLog(
            bag.BagId,
            BagStatus.NEWLY_COLLECTED,
            BagStatus.NEWLY_COLLECTED,
            phlebotomistId,
            startBagAudit.LogId,
            startReason,
            now));

        try
        {
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            throw new HttpException(StatusCodes.Status409Conflict,
                "Phiên lấy máu vừa được cập nhật đồng thời bởi thao tác khác. Vui lòng thử lại.");
        }
        catch (DbUpdateException ex) when (PostgresExceptionHelper.IsUniqueViolation(ex))
        {
            await transaction.RollbackAsync();
            // Hai request bắt đầu cùng lúc: đụng unique session_id hoặc barcode -> trả túi gốc đã được tạo.
            _context.ChangeTracker.Clear();
            var created = await _context.BloodBags
                .AsNoTracking()
                .Include(b => b.BagLot)
                .FirstOrDefaultAsync(b => b.SessionId == sessionId && b.ParentBagId == null);
            if (created != null)
            {
                var createdSessionNeedleIn = await _context.DonationSessions
                    .AsNoTracking()
                    .Where(s => s.SessionId == sessionId)
                    .Select(s => s.NeedleInAt)
                    .FirstOrDefaultAsync();
                return ToStartResponse(created, createdSessionNeedleIn, false);
            }

            throw new HttpException(StatusCodes.Status409Conflict,
                "Không thể khởi tạo túi máu do xung đột dữ liệu đồng thời. Vui lòng thử lại.");
        }

        bag.BagLot = bagLot;
        return ToStartResponse(bag, session.NeedleInAt, true);
    }

    public async Task<SessionDetailDto> VerifySampleTubeAsync(Guid sessionId, VerifySampleTubeRequest request, Guid phlebotomistId)
    {
        if (sessionId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "ID phiên lấy máu không hợp lệ.");
        }

        var scanned = request.ScannedBarcode?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(scanned))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Vui lòng quét hoặc nhập mã vạch ống mẫu.");
        }

        var session = await _context.DonationSessions
            .Include(s => s.BloodBags)
            .FirstOrDefaultAsync(s => s.SessionId == sessionId);

        if (session == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiên lấy máu với ID {sessionId}.");
        }

        if (session.Status != SessionStatus.WAITING_COLLECTION)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Chỉ đối chiếu ống mẫu khi phiên đang trong quá trình lấy máu.");
        }

        var primaryBag = session.BloodBags.FirstOrDefault(b => b.ParentBagId == null);
        if (primaryBag == null)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Phiên chưa bắt đầu lấy máu (chưa sinh mã túi máu).");
        }

        if (!string.Equals(primaryBag.Barcode, scanned, StringComparison.OrdinalIgnoreCase))
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Mã vạch ống mẫu '{scanned}' KHÔNG KHỚP với mã túi máu '{primaryBag.Barcode}'! Vui lòng kiểm tra lại ngay trước khi rút kim.");
        }

        var now = DateTime.UtcNow;
        session.SampleTubeVerified = true;
        session.SampleTubeVerifiedAt = now;

        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "donation_sessions",
            session.SessionId,
            ActionType.UPDATE,
            null,
            new
            {
                sessionId = session.SessionId,
                bagBarcode = primaryBag.Barcode,
                sampleTubeVerified = true,
                sampleTubeVerifiedAt = now
            },
            phlebotomistId,
            $"Xác nhận đối chiếu khớp mã vạch túi máu và ống mẫu xét nghiệm ({primaryBag.Barcode}).",
            _auditContext?.GetClientIpAddress(),
            now));

        await _context.SaveChangesAsync();
        return await GetSessionByIdAsync(sessionId);
    }

    public async Task<SessionDetailDto> UpdatePostDonationAsync(Guid sessionId, PostDonationRequest request, Guid staffId)
    {
        if (sessionId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "ID phiên lấy máu không hợp lệ.");
        }

        var session = await _context.DonationSessions
            .FirstOrDefaultAsync(s => s.SessionId == sessionId);

        if (session == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiên lấy máu với ID {sessionId}.");
        }

        if (session.Status != SessionStatus.COMPLETED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Chỉ ghi nhận theo dõi hậu hiến cho phiên lấy máu đã hoàn tất (COMPLETED).");
        }

        var now = DateTime.UtcNow;
        if (request.ReactionSeverity.HasValue)
        {
            session.PostDonationReactionSeverity = request.ReactionSeverity.Value;
        }

        if (request.PostDonationReaction != null)
        {
            var trimmed = request.PostDonationReaction.Trim();
            session.PostDonationReaction = string.IsNullOrEmpty(trimmed) ? null : trimmed;
        }

        if (request.ConfirmRestCompleted && !session.RestConfirmedAt.HasValue)
        {
            session.RestConfirmedAt = now;
            session.RestConfirmedBy = staffId;
        }

        if (request.IssueCertificate && !session.CertificateIssuedAt.HasValue)
        {
            session.CertificateIssuedAt = now;
        }

        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "donation_sessions",
            session.SessionId,
            ActionType.UPDATE,
            null,
            new
            {
                postDonationReactionSeverity = session.PostDonationReactionSeverity?.ToString(),
                postDonationReaction = session.PostDonationReaction,
                restConfirmedAt = session.RestConfirmedAt,
                certificateIssuedAt = session.CertificateIssuedAt
            },
            staffId,
            "Cập nhật theo dõi hậu hiến máu (phản ứng sau hiến / xác nhận rời khu nghỉ / cấp giấy chứng nhận).",
            _auditContext?.GetClientIpAddress(),
            now));

        await _context.SaveChangesAsync();
        return await GetSessionByIdAsync(sessionId);
    }

    public async Task<CollectionResponse> CompleteCollectionAsync(Guid sessionId, UpdateCollectionRequest request, Guid phlebotomistId)
    {
        if (sessionId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "ID phiên lấy máu không hợp lệ.");
        }

        if (phlebotomistId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status401Unauthorized, "Không tìm thấy thông tin Kỹ thuật viên thực hiện lấy máu.");
        }

        if (request.Status == SessionStatus.WAITING_COLLECTION)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Trạng thái đóng phiên phải là Hoàn tất (COMPLETED) hoặc Hủy/Sự cố (ABORTED).");
        }

        if (request.Status == SessionStatus.COMPLETED)
        {
            if (!request.ActualVolumeMl.HasValue || request.ActualVolumeMl.Value <= 0)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, "Bắt buộc phải nhập thể tích máu thực tế thu được (actualVolumeMl) khi hoàn tất phiên lấy máu.");
            }
        }
        else if (request.Status == SessionStatus.ABORTED)
        {
            if (string.IsNullOrWhiteSpace(request.CollectionIncident))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, "Bắt buộc phải ghi nhận lý do sự cố (collectionIncident) khi hủy hoặc dừng phiên lấy máu.");
            }
        }

        var now = DateTime.UtcNow;

        await using var transaction = await _context.Database.BeginTransactionAsync();

        // Khóa hàng phiên lấy máu trong transaction để chống cộng đúp TotalDonations khi 2 request hoàn tất cùng lúc.
        if (_context.Database.IsRelational())
        {
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM donation_sessions WHERE session_id = {sessionId} FOR UPDATE");
        }

        var session = await _context.DonationSessions
            .Include(s => s.Appointment)
                .ThenInclude(a => a!.Donor)
            .Include(s => s.BloodBags)
            .FirstOrDefaultAsync(s => s.SessionId == sessionId);

        if (session == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiên lấy máu với ID {sessionId}.");
        }

        if (session.Status == SessionStatus.COMPLETED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Phiên lấy máu này đã hoàn tất trước đó, không thể chỉnh sửa.");
        }

        if (session.Status == SessionStatus.ABORTED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Phiên lấy máu này đã bị hủy trước đó.");
        }

        var donor = session.Appointment?.Donor;
        var existingBag = session.BloodBags
            .Where(b => b.ParentBagId == null)
            .OrderBy(b => b.BagId)
            .FirstOrDefault();

        if (request.Status == SessionStatus.COMPLETED && existingBag == null)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                "Phiên lấy máu chưa được bắt đầu (chưa sinh túi máu và in tem). Vui lòng bấm 'Bắt đầu' trước khi hoàn tất.");
        }

        if (request.Status == SessionStatus.COMPLETED)
        {
            if (!session.SampleTubeVerified)
            {
                var inlineCode = request.ConfirmSampleTubeBarcode?.Trim();
                if (!string.IsNullOrWhiteSpace(inlineCode) &&
                    string.Equals(inlineCode, existingBag!.Barcode, StringComparison.OrdinalIgnoreCase))
                {
                    session.SampleTubeVerified = true;
                    session.SampleTubeVerifiedAt = now;
                }
                else
                {
                    throw new HttpException(
                        StatusCodes.Status400BadRequest,
                        "Chưa xác nhận đối chiếu mã vạch túi máu và ống mẫu xét nghiệm. Vui lòng quét/xác nhận mã ống mẫu trước khi hoàn tất thu gom.");
                }
            }

            var targetVolumeMl = BloodBagLabel.VolumeMl(session.TargetVolumeMl);
            var minAllowed = (int)Math.Ceiling(targetVolumeMl * 0.90m);
            var maxAllowed = (int)Math.Floor(targetVolumeMl * 1.10m);
            if (Math.Abs(request.ActualVolumeMl!.Value - targetVolumeMl) > targetVolumeMl * 0.10m)
            {
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    $"Thể tích thực tế ({request.ActualVolumeMl.Value} ml) vượt quá sai số ±10% so với chỉ định {targetVolumeMl} ml (ngưỡng hợp lệ: {minAllowed}–{maxAllowed} ml). Vui lòng ghi nhận sự cố và hủy phiên (ABORTED) nếu thu gom không đạt tỷ lệ máu – chất chống đông.");
            }
        }

        int? durationSeconds = null;
        var isSlowWarning = false;
        if (session.NeedleInAt.HasValue)
        {
            durationSeconds = Math.Max(0, (int)Math.Round((now - session.NeedleInAt.Value).TotalSeconds));
            isSlowWarning = durationSeconds.Value > SlowCollectionWarningSeconds;
            if (request.Status == SessionStatus.COMPLETED &&
                durationSeconds.Value > CriticalSlowCollectionSeconds &&
                string.IsNullOrWhiteSpace(request.CollectionIncident))
            {
                var mins = durationSeconds.Value / 60;
                var secs = durationSeconds.Value % 60;
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    $"Thời gian lấy máu kéo dài {mins} phút {secs} giây (vượt quá 15 phút theo TT 26/2013/TT-BYT). Bắt buộc nhập ghi chú giải trình/hạn chế chế phẩm (collectionIncident) hoặc hủy phiên (ABORTED).");
            }
        }

        var oldSessionStatus = session.Status;
        session.PhlebotomistId = phlebotomistId;
        session.ActualVolumeMl = request.Status == SessionStatus.COMPLETED ? request.ActualVolumeMl : null;
        session.CollectionIncident = string.IsNullOrWhiteSpace(request.CollectionIncident) ? null : request.CollectionIncident.Trim();
        session.Status = request.Status;
        session.CompletedAt = now;
        session.NeedleOutAt = now;
        session.CollectionDurationSeconds = durationSeconds;
        session.IsSlowCollectionWarning = isSlowWarning;

        var clientIp = _auditContext?.GetClientIpAddress();
        string? bloodBagBarcode = null;

        if (request.Status == SessionStatus.COMPLETED)
        {
            if (donor != null)
            {
                donor.TotalDonations += 1;
                donor.LastDonationDate = VietnamClock.CurrentVietnamToday();
            }

            var oldVolumeMl = existingBag!.VolumeMl;
            existingBag.VolumeMl = request.ActualVolumeMl!.Value;
            bloodBagBarcode = existingBag.Barcode;

            var completeReason = AuditLogHelper.TruncateSafe(
                $"Hoàn tất thu gom máu cho túi {existingBag.Barcode} — thể tích thực tế {existingBag.VolumeMl} ml (chỉ định {BloodBagLabel.VolumeMl(session.TargetVolumeMl)} ml).");

            var bagAudit = AuditLogHelper.CreateAuditLog(
                "blood_bags",
                existingBag.BagId,
                ActionType.UPDATE,
                new { status = existingBag.Status.ToString(), volumeMl = oldVolumeMl },
                new { status = existingBag.Status.ToString(), volumeMl = existingBag.VolumeMl, sessionId = session.SessionId },
                phlebotomistId,
                completeReason,
                clientIp,
                now);
            _context.AuditLogs.Add(bagAudit);
            _context.BloodBagStatusLogs.Add(AuditLogHelper.CreateBagStatusLog(
                existingBag.BagId,
                existingBag.Status,
                existingBag.Status,
                phlebotomistId,
                bagAudit.LogId,
                completeReason,
                now));

            _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
                "donation_sessions",
                session.SessionId,
                ActionType.STATUS_CHANGE,
                new { status = oldSessionStatus.ToString() },
                new
                {
                    status = session.Status.ToString(),
                    actualVolumeMl = session.ActualVolumeMl,
                    bloodBagBarcode,
                    phlebotomistId
                },
                phlebotomistId,
                completeReason,
                clientIp,
                now));
        }
        else
        {
            // ABORTED: túi đã sinh (nếu có) bị loại bỏ, không được kho tiếp nhận.
            var reason = AuditLogHelper.TruncateSafe(request.CollectionIncident!.Trim()) ?? request.CollectionIncident!.Trim();

            _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
                "donation_sessions",
                session.SessionId,
                ActionType.STATUS_CHANGE,
                new { status = oldSessionStatus.ToString() },
                new
                {
                    status = session.Status.ToString(),
                    collectionIncident = reason,
                    abortedBagCount = session.BloodBags.Count,
                    phlebotomistId
                },
                phlebotomistId,
                $"Hủy phiên lấy máu (ABORTED): {reason}",
                clientIp,
                now));

            foreach (var bag in session.BloodBags)
            {
                var oldBagStatus = bag.Status;
                bag.Status = BagStatus.DISCARDED;
                bag.DiscardReason = reason;

                var abortBagReason = AuditLogHelper.TruncateSafe(
                    $"Hủy túi máu {bag.Barcode} do sự cố thu gom (ABORTED): {reason}");

                var bagAudit = AuditLogHelper.CreateAuditLog(
                    "blood_bags",
                    bag.BagId,
                    ActionType.STATUS_CHANGE,
                    new { status = oldBagStatus.ToString(), barcode = bag.Barcode },
                    new { status = BagStatus.DISCARDED.ToString(), barcode = bag.Barcode, discardReason = reason },
                    phlebotomistId,
                    abortBagReason,
                    clientIp,
                    now);
                _context.AuditLogs.Add(bagAudit);
                _context.BloodBagStatusLogs.Add(AuditLogHelper.CreateBagStatusLog(
                    bag.BagId,
                    oldBagStatus,
                    BagStatus.DISCARDED,
                    phlebotomistId,
                    bagAudit.LogId,
                    abortBagReason,
                    now));
            }
        }

        try
        {
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            throw new HttpException(StatusCodes.Status409Conflict,
                "Phiên lấy máu hoặc túi máu vừa được cập nhật đồng thời bởi thao tác khác. Vui lòng tải lại dữ liệu.");
        }

        string message = request.Status == SessionStatus.COMPLETED
            ? "Thu gom máu thành công. Túi máu đã sẵn sàng để chờ xét nghiệm và nhập kho."
            : "Đã ghi nhận sự cố và hủy phiên lấy máu.";

        return new CollectionResponse
        {
            SessionId = session.SessionId,
            Status = session.Status.ToString(),
            ActualVolumeMl = session.ActualVolumeMl,
            CompletedAt = now,
            NeedleInAt = session.NeedleInAt,
            NeedleOutAt = session.NeedleOutAt,
            CollectionDurationSeconds = session.CollectionDurationSeconds,
            IsSlowCollectionWarning = session.IsSlowCollectionWarning,
            BloodBagId = bloodBagBarcode,
            Message = message
        };
    }

    /// <summary>Tem máu bắt buộc có nhóm máu thật: thiếu ABO hoặc Rh thì chặn, không đoán mặc định.</summary>
    private static (BloodType BloodType, RhFactor Rh) RequireBloodGroup(Donor? donor)
    {
        var bloodType = donor?.BloodType;
        var rh = donor?.RhFactor;

        if (bloodType is null || rh is null)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                "Người hiến chưa có nhóm máu (ABO/Rh). Vui lòng cập nhật nhóm máu ở bước khám sàng lọc trước khi lấy máu.");
        }

        return (bloodType.Value, rh.Value);
    }

    private async Task<BloodComponentType> GetOrCreateWholeBloodTypeAsync()
    {
        var wb = await _context.BloodComponentTypes
            .FirstOrDefaultAsync(ct => ct.TypeCode == ComponentCode.WB);

        if (wb != null) return wb;

        wb = new BloodComponentType
        {
            TypeCode = ComponentCode.WB,
            TypeName = "Máu toàn phần",
            LifeDays = 35,
            StorageTemperature = "2°C - 6°C",
            Description = "Máu toàn phần thu gom từ người hiến máu tình nguyện"
        };
        _context.BloodComponentTypes.Add(wb);
        await _context.SaveChangesAsync();
        return wb;
    }

    private static BloodBag BuildBag(
        DonationSession session,
        BloodType bloodType,
        RhFactor rh,
        BloodComponentType wb,
        BagLot bagLot,
        int lifeDays,
        int volumeMl,
        DateTime now) => new()
    {
        Barcode = BloodBagLabel.BuildBarcode(bloodType, rh, volumeMl, now, session.SessionId),
        SessionId = session.SessionId,
        BagLotId = bagLot.BagLotId,
        BagLotNumber = bagLot.LotNumber,
        ComponentTypeId = wb.ComponentTypeId,
        BloodType = bloodType,
        RhFactor = rh,
        VolumeMl = volumeMl,
        CollectedAt = now,
        ExpiredAt = now.AddDays(lifeDays),
        Status = BagStatus.NEWLY_COLLECTED,
        CreatedAt = now
    };

    private static StartCollectionResponse ToStartResponse(BloodBag bag, DateTime? needleInAt, bool isNew) => new()
    {
        SessionId = bag.SessionId ?? Guid.Empty,
        BagId = bag.BagId,
        Barcode = bag.Barcode,
        BloodGroup = BloodBagLabel.GroupLabel(bag.BloodType, bag.RhFactor),
        VolumeMl = bag.VolumeMl,
        CollectedAt = bag.CollectedAt,
        ExpiredAt = bag.ExpiredAt,
        NeedleInAt = needleInAt,
        BagLotId = bag.BagLotId,
        BagLotNumber = bag.BagLotNumber ?? bag.BagLot?.LotNumber,
        BagType = bag.BagLot?.BagType.ToString(),
        AnticoagulantType = bag.BagLot?.AnticoagulantType.ToString(),
        Status = bag.Status.ToString(),
        IsNewBag = isNew,
        Message = isNew
            ? $"Đã tạo túi máu {bag.Barcode} (Lô {bag.BagLotNumber}). Vui lòng dán tem, đối chiếu ống mẫu và tiến hành thu gom."
            : $"Phiên này đã có túi máu {bag.Barcode}."
    };
}