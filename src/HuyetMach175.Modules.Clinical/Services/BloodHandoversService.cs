using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Clinical.DTOs.BloodHandovers;
using HuyetMach175.Modules.Clinical.DTOs.Common;
using HuyetMach175.Modules.Clinical.Mappings;
using HuyetMach175.Modules.Clinical.Processing;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using HuyetMach175.SharedKernel.Notifications;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HuyetMach175.Modules.Clinical.Services;

public class BloodHandoversService : IBloodHandoversService
{
    private readonly ApplicationDbContext _context;
    private readonly INotificationIngestionService? _notificationService;
    private readonly ILogger<BloodHandoversService>? _logger;

    public BloodHandoversService(
        ApplicationDbContext context,
        INotificationIngestionService? notificationService = null,
        ILogger<BloodHandoversService>? logger = null)
    {
        _context = context;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task<HandoverSessionDto> CreateHandoverSessionAsync(CreateHandoverSessionRequest request, Guid userId, string? ipAddress)
    {
        await BloodRequestProcessing.EnsureActiveUserAsync(_context, userId, "Thông tin kỹ thuật viên xuất kho không hợp lệ.");

        if (request.TimeoutMinutes < 3 || request.TimeoutMinutes > 5)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Thời gian chờ xác nhận phiên bàn giao phải từ 3 đến 5 phút.");
        }

        if (request.RequestId.HasValue && request.RequestId.Value == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã phiếu yêu cầu (requestId) không hợp lệ.");
        }

        var normalizedBarcodes = BloodHandoverProcessing.NormalizeAndValidateBarcodes(request.Barcodes, "barcodes");

        var now = DateTime.UtcNow;
        await BloodHandoverProcessing.ExpireOverdueSessionsAndClearTrackerAsync(_context, now);

        HandoverNotificationPayload? dispatchNotice = null;
        var sessionId = await PostgresExceptionHelper.ExecuteWithUniqueRetryAsync(
            _context,
            async () =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync();

                var (bags, allocations, bloodRequest) = await BloodHandoverProcessing.LoadAndValidateReservedBatchAsync(
                    _context,
                    normalizedBarcodes,
                    request.RequestId,
                    now);

                var bagById = bags.ToDictionary(b => b.BagId);
                BloodHandoverProcessing.ValidateCrossmatchForDispatch(
                    bloodRequest,
                    allocations.Select(a => (a, bagById.GetValueOrDefault(a.BagId))));

                var sessionCode = await BloodRequestProcessing.GenerateHandoverSessionCodeAsync(_context, now);
                var expiresAt = now.AddMinutes(request.TimeoutMinutes);

                var session = new BloodHandoverSession
                {
                    SessionCode = sessionCode,
                    RequestId = bloodRequest.RequestId,
                    InitiatedBy = userId,
                    DispatchedBy = userId,
                    Status = HandoverSessionStatus.DISPATCHED,
                    CreatedAt = now,
                    DispatchedAt = now,
                    ExpiresAt = expiresAt,
                    Items = allocations.Select(a => new BloodHandoverSessionItem
                    {
                        AllocationId = a.AllocationId,
                        BagId = a.BagId,
                        IsScannedAtDispatch = true,
                        ScannedAt = now
                    }).ToList()
                };

                _context.BloodHandoverSessions.Add(session);
                await _context.SaveChangesAsync();

                var dispatchVolumeMl = bags.Sum(b => b.VolumeMl);
                var dispatchAuditLog = BloodHandoverProcessing.BuildAuditLog(
                    "blood_handover_sessions",
                    session.HandoverSessionId,
                    ActionType.INSERT,
                    null,
                    new
                    {
                        sessionCode = session.SessionCode,
                        status = session.Status.ToString(),
                        requestId = bloodRequest.RequestId,
                        requestCode = bloodRequest.RequestCode,
                        timeoutMinutes = request.TimeoutMinutes,
                        expiresAt,
                        totalVolumeMl = dispatchVolumeMl,
                        bagIds = bags.Select(b => b.BagId).ToList(),
                        barcodes = bags.Select(b => b.Barcode).ToList()
                    },
                    userId,
                    ipAddress,
                    $"Khởi tạo phiên bàn giao {session.SessionCode} ({bags.Count} túi, {dispatchVolumeMl} ml) cho phiếu {bloodRequest.RequestCode}.",
                    now);
                _context.AuditLogs.Add(dispatchAuditLog);
                await _context.SaveChangesAsync();

                var dispatchNote = AuditLogHelper.TruncateSafe(
                    $"KTV chốt xuất lô bàn giao {session.SessionCode} cho phiếu {bloodRequest.RequestCode}.");
                foreach (var bag in bags)
                {
                    _context.BloodBagStatusLogs.Add(AuditLogHelper.CreateBagStatusLog(
                        bag.BagId,
                        BagStatus.RESERVED,
                        BagStatus.RESERVED,
                        userId,
                        dispatchAuditLog.LogId,
                        dispatchNote,
                        now,
                        reasonCode: "HANDOVER_DISPATCHED"));
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                dispatchNotice = new HandoverNotificationPayload(
                    session.HandoverSessionId,
                    session.SessionCode,
                    bloodRequest.RequestId,
                    bloodRequest.RequestCode,
                    bloodRequest.PatientName,
                    bloodRequest.UrgencyLevel,
                    bloodRequest.DoctorId,
                    bloodRequest.Doctor?.DepartmentId,
                    bags.Count,
                    request.TimeoutMinutes,
                    expiresAt);

                return session.HandoverSessionId;
            },
            "Không thể sinh mã phiên bàn giao do có nhiều yêu cầu đồng thời. Vui lòng thử lại.");

        if (dispatchNotice != null)
        {
            await NotifyHandoverDispatchedAsync(dispatchNotice);
        }

        return await BloodHandoverProcessing.LoadSessionDtoAsync(_context, sessionId, userId, now);
    }

    public async Task<HandoverSessionDto> OpenHandoverBatchAsync(OpenHandoverBatchRequest request, Guid userId, string? ipAddress)
    {
        await BloodRequestProcessing.EnsureActiveUserAsync(_context, userId, "Thông tin kỹ thuật viên mở lô bàn giao không hợp lệ.");

        if (request.RequestId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã phiếu yêu cầu (requestId) không hợp lệ.");
        }

        if (request.TimeoutMinutes < 3 || request.TimeoutMinutes > 15)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Thời gian chuẩn bị lô bàn giao (PREPARING) phải từ 3 đến 15 phút.");
        }

        var notes = request.Notes?.Trim();
        if (!string.IsNullOrWhiteSpace(notes) && notes.Length > 500)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Ghi chú tối đa 500 ký tự.");
        }

        var now = DateTime.UtcNow;
        await BloodHandoverProcessing.ExpireOverdueSessionsAndClearTrackerAsync(_context, now);

        var sessionId = await PostgresExceptionHelper.ExecuteWithUniqueRetryAsync(
            _context,
            async () =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync();

                var (bags, allocations, bloodRequest) = await BloodHandoverProcessing.LoadAllocatedBagsForOpenBatchAsync(
                    _context,
                    request.RequestId,
                    request.Barcodes,
                    now);

                var sessionCode = await BloodRequestProcessing.GenerateHandoverSessionCodeAsync(_context, now);
                var expiresAt = now.AddMinutes(request.TimeoutMinutes);

                var session = new BloodHandoverSession
                {
                    SessionCode = sessionCode,
                    RequestId = bloodRequest.RequestId,
                    InitiatedBy = userId,
                    Status = HandoverSessionStatus.PREPARING,
                    Notes = string.IsNullOrWhiteSpace(notes) ? null : notes,
                    CreatedAt = now,
                    ExpiresAt = expiresAt,
                    Items = allocations.Select(a => new BloodHandoverSessionItem
                    {
                        AllocationId = a.AllocationId,
                        BagId = a.BagId,
                        IsScannedAtDispatch = false,
                        ScannedAt = null
                    }).ToList()
                };

                _context.BloodHandoverSessions.Add(session);
                await _context.SaveChangesAsync();

                _context.AuditLogs.Add(BloodHandoverProcessing.BuildAuditLog(
                    "blood_handover_sessions",
                    session.HandoverSessionId,
                    ActionType.INSERT,
                    null,
                    new
                    {
                        batchCode = session.SessionCode,
                        status = session.Status.ToString(),
                        requestId = bloodRequest.RequestId,
                        requestCode = bloodRequest.RequestCode,
                        bagIds = bags.Select(b => b.BagId).ToList(),
                        barcodes = bags.Select(b => b.Barcode).ToList()
                    },
                    userId,
                    ipAddress,
                    $"Mở phiên đóng gói lô bàn giao {session.SessionCode} ({bags.Count} túi giữ chỗ) cho phiếu {bloodRequest.RequestCode}.",
                    now));

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return session.HandoverSessionId;
            },
            "Không thể sinh mã lô bàn giao do có nhiều yêu cầu đồng thời. Vui lòng thử lại.");

        return await BloodHandoverProcessing.LoadSessionDtoAsync(_context, sessionId, userId, now);
    }

    public async Task<HandoverSessionDto> ScanBagForDispatchAsync(Guid sessionId, ScanBagForDispatchRequest request, Guid userId, string? ipAddress)
    {
        await BloodRequestProcessing.EnsureActiveUserAsync(_context, userId, "Thông tin kỹ thuật viên quét túi không hợp lệ.");

        if (sessionId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã phiên bàn giao (sessionId) không hợp lệ.");
        }

        var bagCode = request.BagCode?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(bagCode))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã barcode túi máu (bagCode) không được để trống.");
        }

        var now = DateTime.UtcNow;
        await BloodHandoverProcessing.ExpireOverdueSessionsAndClearTrackerAsync(_context, now);

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var session = await BloodHandoverProcessing.BuildSessionDetailQuery(_context)
            .FirstOrDefaultAsync(s => s.HandoverSessionId == sessionId);

        if (session == null || session.Request == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiên bàn giao #{sessionId}.");
        }

        if (session.Status != HandoverSessionStatus.PREPARING)
        {
            throw new HttpException(
                StatusCodes.Status409Conflict,
                $"Phiên bàn giao {session.SessionCode} đang ở trạng thái '{session.Status}', chỉ có thể quét thêm túi khi phiên đang chuẩn bị (PREPARING).");
        }

        var matchedItem = session.Items.FirstOrDefault(i =>
            i.Bag != null &&
            string.Equals(i.Bag.Barcode, bagCode, StringComparison.OrdinalIgnoreCase));

        if (matchedItem == null)
        {
            var bagExists = await _context.BloodBags
                .AsNoTracking()
                .AnyAsync(b => b.Barcode.ToLower() == bagCode.ToLowerInvariant());

            if (!bagExists)
            {
                throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy túi máu có mã vạch '{bagCode}'.");
            }

            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Túi máu '{bagCode}' không nằm trong danh sách phân bổ của phiên bàn giao {session.SessionCode}.");
        }

        var bag = matchedItem.Bag!;
        var allocation = matchedItem.Allocation!;

        if (bag.Status == BagStatus.LOCKED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Túi máu {bag.Barcode} đang ở trạng thái khóa (LOCKED), không thể quét xuất kho.");
        }

        if (bag.Status != BagStatus.RESERVED || allocation.Status != AllocationStatus.RESERVED)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Túi máu {bag.Barcode} không còn ở trạng thái giữ chỗ (RESERVED) để xuất kho.");
        }

        if (bag.ExpiredAt <= now)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Túi máu {bag.Barcode} đã hết hạn sử dụng vào {bag.ExpiredAt:dd/MM/yyyy HH:mm}, không thể quét xuất kho.");
        }

        if (matchedItem.IsScannedAtDispatch)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Túi máu {bag.Barcode} đã được quét xác nhận vào lô {session.SessionCode} trước đó.");
        }

        matchedItem.IsScannedAtDispatch = true;
        matchedItem.ScannedAt = now;

        _context.AuditLogs.Add(BloodHandoverProcessing.BuildAuditLog(
            "blood_handover_session_items",
            matchedItem.ItemId,
            ActionType.UPDATE,
            new { isScannedAtDispatch = false, scannedAt = (DateTime?)null },
            new
            {
                batchCode = session.SessionCode,
                bagId = bag.BagId,
                barcode = bag.Barcode,
                isScannedAtDispatch = true,
                scannedAt = now
            },
            userId,
            ipAddress,
            $"BBNK quét xác nhận túi {bag.Barcode} vào lô {session.SessionCode}.",
            now));

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return await BloodHandoverProcessing.LoadSessionDtoAsync(_context, session.HandoverSessionId, userId, now);
    }

    public async Task<HandoverSessionDto> DispatchHandoverBatchAsync(Guid sessionId, DispatchHandoverBatchRequest? request, Guid userId, string? ipAddress)
    {
        await BloodRequestProcessing.EnsureActiveUserAsync(_context, userId, "Thông tin kỹ thuật viên chốt xuất kho không hợp lệ.");

        if (sessionId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã phiên bàn giao (sessionId) không hợp lệ.");
        }

        var timeoutMinutes = request?.TimeoutMinutes ?? 5;
        if (timeoutMinutes < 3 || timeoutMinutes > 5)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Thời gian chờ xác nhận lô bàn giao tại quầy (DISPATCHED) phải từ 3 đến 5 phút.");
        }

        var allowPartial = request?.AllowPartialDispatch ?? false;
        var partialReason = request?.PartialDispatchReason?.Trim();
        var notes = request?.Notes?.Trim();

        if (!string.IsNullOrWhiteSpace(partialReason) && partialReason.Length > 255)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Lý do chốt xuất một phần tối đa 255 ký tự.");
        }

        if (!string.IsNullOrWhiteSpace(notes) && notes.Length > 500)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Ghi chú tối đa 500 ký tự.");
        }

        var now = DateTime.UtcNow;
        await BloodHandoverProcessing.ExpireOverdueSessionsAndClearTrackerAsync(_context, now);

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var session = await BloodHandoverProcessing.BuildSessionDetailQuery(_context)
            .FirstOrDefaultAsync(s => s.HandoverSessionId == sessionId);

        if (session == null || session.Request == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiên bàn giao #{sessionId}.");
        }

        if (session.Status == HandoverSessionStatus.DISPATCHED || session.Status == HandoverSessionStatus.RECEIVED)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Lô bàn giao {session.SessionCode} đã được chốt xuất trước đó (trạng thái '{session.Status}').");
        }

        if (session.Status != HandoverSessionStatus.PREPARING)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Lô bàn giao {session.SessionCode} đang ở trạng thái '{session.Status}', không thể chốt xuất kho.");
        }

        var scannedItems = session.Items.Where(i => i.IsScannedAtDispatch).ToList();
        var unscannedItems = session.Items.Where(i => !i.IsScannedAtDispatch).ToList();

        if (scannedItems.Count == 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Chưa có túi máu nào được quét xác nhận trong lô {session.SessionCode}. Vui lòng quét ít nhất 1 túi trước khi chốt xuất.");
        }

        if (unscannedItems.Count > 0)
        {
            if (!allowPartial)
            {
                var missingCodes = unscannedItems.Select(i => i.Bag?.Barcode ?? i.BagId.ToString());
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    $"Còn {unscannedItems.Count} túi chưa được quét xác nhận vào lô: [{string.Join(", ", missingCodes)}]. Vui lòng quét đủ hoặc chọn chốt xuất một phần kèm lý do.");
            }

            if (string.IsNullOrWhiteSpace(partialReason))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, "Khi chốt xuất một phần các túi đã quét, bắt buộc nhập lý do (partialDispatchReason).");
            }

            foreach (var removedItem in unscannedItems)
            {
                session.Items.Remove(removedItem);
            }
            _context.BloodHandoverSessionItems.RemoveRange(unscannedItems);
        }

        var invalidItems = scannedItems
            .Where(i => i.Bag == null || i.Allocation == null || i.Bag.Status != BagStatus.RESERVED || i.Allocation.Status != AllocationStatus.RESERVED)
            .ToList();
        if (invalidItems.Count > 0)
        {
            var badCodes = invalidItems.Select(i => i.Bag?.Barcode ?? i.BagId.ToString());
            throw new HttpException(StatusCodes.Status409Conflict, $"Một hoặc nhiều túi trong lô không còn ở trạng thái giữ chỗ (RESERVED): {string.Join(", ", badCodes)}.");
        }

        var expiredBags = scannedItems.Where(i => i.Bag!.ExpiredAt <= now).Select(i => i.Bag!.Barcode).ToList();
        if (expiredBags.Count > 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Không thể chốt xuất lô chứa túi máu đã hết hạn sử dụng: {string.Join(", ", expiredBags)}.");
        }

        BloodHandoverProcessing.ValidateCrossmatchForDispatch(
            session.Request,
            scannedItems.Select(i => (i.Allocation!, i.Bag)));

        var expiresAt = now.AddMinutes(timeoutMinutes);
        session.Status = HandoverSessionStatus.DISPATCHED;
        session.DispatchedBy = userId;
        session.DispatchedAt = now;
        session.ExpiresAt = expiresAt;

        if (!string.IsNullOrWhiteSpace(partialReason) || !string.IsNullOrWhiteSpace(notes))
        {
            var combinedNotes = string.Join(" | ", new[] { notes, partialReason != null ? $"Xuất một phần: {partialReason}" : null }
                .Where(s => !string.IsNullOrWhiteSpace(s)));
            session.Notes = combinedNotes.Length <= 500 ? combinedNotes : combinedNotes[..500];
        }

        var dispatchedVolumeMl = scannedItems.Sum(i => i.Bag?.VolumeMl ?? 0);
        var dispatchAuditLog = BloodHandoverProcessing.BuildAuditLog(
            "blood_handover_sessions",
            session.HandoverSessionId,
            ActionType.STATUS_CHANGE,
            new { status = HandoverSessionStatus.PREPARING.ToString() },
            new
            {
                batchCode = session.SessionCode,
                status = session.Status.ToString(),
                dispatchedBy = userId,
                dispatchedAt = now,
                expiresAt,
                totalVolumeMl = dispatchedVolumeMl,
                dispatchedBarcodes = scannedItems.Select(i => i.Bag!.Barcode).ToList(),
                removedUnscannedBarcodes = unscannedItems.Select(i => i.Bag?.Barcode).ToList(),
                partialDispatchReason = partialReason
            },
            userId,
            ipAddress,
            $"BBNK chốt xuất kho lô {session.SessionCode} ({scannedItems.Count} túi, {dispatchedVolumeMl} ml) cho phiếu {session.Request.RequestCode}.",
            now);
        _context.AuditLogs.Add(dispatchAuditLog);
        await _context.SaveChangesAsync();

        var dispatchNote = AuditLogHelper.TruncateSafe(
            $"KTV chốt xuất lô bàn giao {session.SessionCode} cho phiếu {session.Request.RequestCode}.");
        foreach (var item in scannedItems)
        {
            _context.BloodBagStatusLogs.Add(AuditLogHelper.CreateBagStatusLog(
                item.BagId,
                BagStatus.RESERVED,
                BagStatus.RESERVED,
                userId,
                dispatchAuditLog.LogId,
                dispatchNote,
                now,
                reasonCode: "HANDOVER_DISPATCHED"));
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        await NotifyHandoverDispatchedAsync(new HandoverNotificationPayload(
            session.HandoverSessionId,
            session.SessionCode,
            session.Request.RequestId,
            session.Request.RequestCode,
            session.Request.PatientName,
            session.Request.UrgencyLevel,
            session.Request.DoctorId,
            session.Request.Doctor?.DepartmentId,
            scannedItems.Count,
            timeoutMinutes,
            expiresAt));

        return await BloodHandoverProcessing.LoadSessionDtoAsync(_context, session.HandoverSessionId, userId, now);
    }

    public async Task<HandoverSessionDto> GetHandoverBatchByCodeAsync(string batchCode, Guid userId)
    {
        var currentUser = await BloodRequestProcessing.LoadActiveUserAsync(_context, userId, "Thông tin người dùng không hợp lệ.");

        var normalizedCode = batchCode?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedCode))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã barcode lô bàn giao (batchCode) không được để trống.");
        }

        var now = DateTime.UtcNow;
        await BloodHandoverProcessing.ExpireOverdueSessionsAndClearTrackerAsync(_context, now);

        var session = await BloodHandoverProcessing.BuildSessionDetailQuery(_context)
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.SessionCode.ToLower() == normalizedCode.ToLowerInvariant());

        if (session == null || session.Request == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy lô bàn giao với mã '{normalizedCode}'.");
        }

        var hasHospitalWideAccess = await BloodRequestProcessing.HasHospitalWideClinicalAccessAsync(
            _context,
            userId,
            "BLOOD_REQUEST_ALL_VIEW",
            "BLOOD_REQUEST_APPROVE");
        if (!hasHospitalWideAccess)
        {
            BloodRequestProcessing.EnsureSameDepartmentAccess(
                currentUser,
                session.Request,
                "Bạn chỉ có quyền tra cứu lô bàn giao thuộc khoa của mình.");
        }

        return session.ToDto(userId, now);
    }

    public async Task<HandoverSessionDto> ConfirmReceiveHandoverBatchAsync(string batchCode, ConfirmReceiveHandoverBatchRequest? request, Guid userId, string? ipAddress)
    {
        var currentUser = await BloodRequestProcessing.LoadActiveUserAsync(_context, userId, "Thông tin người nhận không hợp lệ.");

        var normalizedCode = batchCode?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedCode))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã barcode lô bàn giao (batchCode) không được để trống.");
        }

        var now = DateTime.UtcNow;
        await BloodHandoverProcessing.ExpireOverdueSessionsAndClearTrackerAsync(_context, now);

        var loweredCode = normalizedCode.ToLowerInvariant();
        await using var transaction = await _context.Database.BeginTransactionAsync();

        if (_context.Database.IsRelational())
        {
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM blood_handover_sessions WHERE LOWER(session_code) = {loweredCode} FOR UPDATE");
        }

        var session = await BloodHandoverProcessing.BuildSessionDetailQuery(_context)
            .Include(s => s.Request)
                .ThenInclude(r => r!.Items)
            .Include(s => s.Request)
                .ThenInclude(r => r!.Allocations)
            .FirstOrDefaultAsync(s => s.SessionCode.ToLower() == loweredCode);

        if (session == null || session.Request == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy lô bàn giao với mã '{normalizedCode}'.");
        }

        BloodRequestProcessing.EnsureSameDepartmentAccess(
            currentUser,
            session.Request,
            "Bạn chỉ có quyền xác nhận nhận lô bàn giao cho phiếu yêu cầu thuộc khoa của mình.");

        BloodHandoverProcessing.ValidateConfirmReceiveBatchState(session, request?.ConfirmedBagCount, now);
        BloodHandoverProcessing.ValidateExpectedPatientCode(session.Request, userId, request?.ExpectedPatientCode);

        try
        {
            await CompleteSessionReceiptAsync(
                session,
                userId,
                ipAddress,
                now,
                $"Lâm sàng quét mã lô {session.SessionCode} và xác nhận tiếp nhận đủ {session.Items.Count} túi cho phiếu {session.Request.RequestCode}.");

            await transaction.CommitAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            throw new HttpException(StatusCodes.Status409Conflict,
                $"Lô bàn giao {session.SessionCode} hoặc túi máu trong lô vừa được cập nhật đồng thời. Vui lòng tải lại và kiểm tra.");
        }

        return await BloodHandoverProcessing.LoadSessionDtoAsync(_context, session.HandoverSessionId, userId, now);
    }

    public async Task<List<HandoverSessionDto>> GetPendingHandoverSessionsAsync(PendingHandoverSessionFilterDto filter, Guid userId)
    {
        var currentUser = await BloodRequestProcessing.LoadActiveUserAsync(_context, userId, "Thông tin người dùng không hợp lệ.");

        if (filter.DoctorId.HasValue && filter.DoctorId.Value == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã bác sĩ (doctorId) không hợp lệ.");
        }

        var now = DateTime.UtcNow;
        await BloodHandoverProcessing.ExpireOverdueSessionsAndClearTrackerAsync(_context, now);

        var hasHospitalWideAccess = await BloodRequestProcessing.HasHospitalWideClinicalAccessAsync(
            _context,
            userId,
            "BLOOD_REQUEST_ALL_VIEW",
            "BLOOD_REQUEST_APPROVE");

        var query = BloodHandoverProcessing.BuildSessionDetailQuery(_context)
            .AsNoTracking()
            .Where(s => s.Status == HandoverSessionStatus.DISPATCHED && s.Request != null);

        if (!hasHospitalWideAccess)
        {
            var departmentId = currentUser.DepartmentId;
            query = query.Where(s => s.Request!.Doctor != null && s.Request.Doctor.DepartmentId == departmentId);
        }

        if (!string.IsNullOrWhiteSpace(filter.SessionCode))
        {
            var sessionKw = filter.SessionCode.Trim();
            query = query.Where(s => EF.Functions.ILike(s.SessionCode, $"%{sessionKw}%"));
        }

        if (!string.IsNullOrWhiteSpace(filter.RequestCode))
        {
            var requestKw = filter.RequestCode.Trim();
            query = query.Where(s => EF.Functions.ILike(s.Request!.RequestCode, $"%{requestKw}%"));
        }

        if (filter.DoctorId.HasValue)
        {
            var doctorId = filter.DoctorId.Value;
            query = query.Where(s => s.Request!.DoctorId == doctorId);
        }

        if (!string.IsNullOrWhiteSpace(filter.DoctorName))
        {
            var doctorNameKw = filter.DoctorName.Trim();
            query = query.Where(s => s.Request!.Doctor != null && EF.Functions.ILike(s.Request.Doctor.FullName, $"%{doctorNameKw}%"));
        }

        var sessions = await query.ToListAsync();

        return sessions
            .Select(s => s.ToDto(userId, now))
            .OrderByDescending(dto => dto.IsOwnRequest)
            .ThenBy(dto => BloodCompatibilityRules.GetUrgencyRank(dto.UrgencyLevel))
            .ThenBy(dto => dto.ExpiresAt)
            .ThenBy(dto => dto.HandoverSessionId)
            .ToList();
    }

    public async Task<HandoverSessionDto> GetHandoverSessionByIdAsync(Guid sessionId, Guid userId)
    {
        var currentUser = await BloodRequestProcessing.LoadActiveUserAsync(_context, userId, "Thông tin người dùng không hợp lệ.");

        if (sessionId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã phiên bàn giao (sessionId) không hợp lệ.");
        }

        var now = DateTime.UtcNow;
        await BloodHandoverProcessing.ExpireOverdueSessionsAndClearTrackerAsync(_context, now);

        var session = await BloodHandoverProcessing.BuildSessionDetailQuery(_context)
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.HandoverSessionId == sessionId);

        if (session == null || session.Request == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiên bàn giao #{sessionId}.");
        }

        var hasHospitalWideAccess = await BloodRequestProcessing.HasHospitalWideClinicalAccessAsync(
            _context,
            userId,
            "BLOOD_REQUEST_ALL_VIEW",
            "BLOOD_REQUEST_APPROVE");
        if (!hasHospitalWideAccess)
        {
            BloodRequestProcessing.EnsureSameDepartmentAccess(
                currentUser,
                session.Request,
                "Bạn chỉ có quyền xem phiên bàn giao thuộc khoa của mình.");
        }

        return session.ToDto(userId, now);
    }

    public async Task<HandoverSessionDto> ConfirmHandoverSessionAsync(Guid sessionId, ConfirmHandoverSessionRequest request, Guid userId, string? ipAddress)
    {
        var currentUser = await BloodRequestProcessing.LoadActiveUserAsync(_context, userId, "Thông tin người nhận không hợp lệ.");

        if (sessionId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã phiên bàn giao (sessionId) không hợp lệ.");
        }

        var scannedBarcodes = BloodHandoverProcessing.NormalizeAndValidateBarcodes(request.ScannedBarcodes, "scannedBarcodes");

        var now = DateTime.UtcNow;
        await BloodHandoverProcessing.ExpireOverdueSessionsAndClearTrackerAsync(_context, now);

        await using var transaction = await _context.Database.BeginTransactionAsync();

        if (_context.Database.IsRelational())
        {
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM blood_handover_sessions WHERE handover_session_id = {sessionId} FOR UPDATE");
        }

        var session = await BloodHandoverProcessing.BuildSessionDetailQuery(_context)
            .Include(s => s.Request)
                .ThenInclude(r => r!.Items)
            .Include(s => s.Request)
                .ThenInclude(r => r!.Allocations)
            .FirstOrDefaultAsync(s => s.HandoverSessionId == sessionId);

        if (session == null || session.Request == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiên bàn giao #{sessionId}.");
        }

        BloodRequestProcessing.EnsureSameDepartmentAccess(
            currentUser,
            session.Request,
            "Bạn chỉ có quyền xác nhận phiên bàn giao cho phiếu yêu cầu thuộc khoa của mình.");

        BloodHandoverProcessing.ValidateConfirmSessionStateAndBarcodes(session, scannedBarcodes, now);
        BloodHandoverProcessing.ValidateExpectedPatientCode(session.Request, userId, request.ExpectedPatientCode);

        try
        {
            await CompleteSessionReceiptAsync(
                session,
                userId,
                ipAddress,
                now,
                $"Lâm sàng xác nhận bàn giao phiên {session.SessionCode} ({session.Items.Count} túi) cho phiếu {session.Request.RequestCode}.");

            await transaction.CommitAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            throw new HttpException(StatusCodes.Status409Conflict,
                $"Phiên bàn giao {session.SessionCode} hoặc túi máu trong phiên vừa được cập nhật đồng thời. Vui lòng tải lại và kiểm tra.");
        }

        return await BloodHandoverProcessing.LoadSessionDtoAsync(_context, session.HandoverSessionId, userId, now);
    }

    private async Task CompleteSessionReceiptAsync(
        BloodHandoverSession session,
        Guid userId,
        string? ipAddress,
        DateTime now,
        string auditReason)
    {
        var oldRequestStatus = session.Request!.Status;
        var bagChanges = new List<(BloodBag Bag, Guid? OldLocationId)>();

        session.Status = HandoverSessionStatus.RECEIVED;
        session.ConfirmedBy = userId;
        session.ConfirmedAt = now;

        foreach (var item in session.Items)
        {
            var bag = item.Bag!;
            var allocation = item.Allocation!;

            bagChanges.Add((bag, bag.LocationId));
            bag.Status = BagStatus.ISSUED;
            bag.LocationId = null;

            allocation.Status = AllocationStatus.COMPLETED;
            allocation.IssuedBy = session.DispatchedBy ?? session.InitiatedBy;
            allocation.IssuedAt = now;
            allocation.ReceivedBy = userId;
        }

        var allItemsAllocated = session.Request.Items.Count > 0 &&
                                session.Request.Items.All(i => BloodVolumeAllocationPolicy.IsItemFulfilled(i, i.ComponentType?.TypeCode));
        var allAllocationsDone = session.Request.Allocations
            .All(a => a.Status == AllocationStatus.COMPLETED ||
                      a.Status == AllocationStatus.RETURNED ||
                      a.Status == AllocationStatus.CANCELLED);

        if (allItemsAllocated && allAllocationsDone)
        {
            session.Request.Status = RequestStatus.COMPLETED;
        }

        var receivedVolumeMl = session.Items.Sum(i => i.Bag?.VolumeMl ?? 0);
        var auditLog = BloodHandoverProcessing.BuildAuditLog(
            "blood_handover_sessions",
            session.HandoverSessionId,
            ActionType.STATUS_CHANGE,
            new
            {
                sessionStatus = HandoverSessionStatus.DISPATCHED.ToString(),
                requestStatus = oldRequestStatus.ToString(),
                bags = bagChanges.Select(bc => new
                {
                    bagId = bc.Bag.BagId,
                    bagStatus = BagStatus.RESERVED.ToString(),
                    locationId = bc.OldLocationId
                }).ToList()
            },
            new
            {
                batchCode = session.SessionCode,
                sessionStatus = session.Status.ToString(),
                requestStatus = session.Request.Status.ToString(),
                confirmedBy = userId,
                confirmedAt = now,
                totalVolumeMl = receivedVolumeMl,
                barcodes = session.Items.Select(i => i.Bag!.Barcode).ToList(),
                patientCode = session.Request.PatientCode
            },
            userId,
            ipAddress,
            AuditLogHelper.TruncateSafe($"{auditReason} Tổng thể tích: {receivedVolumeMl} ml.") ?? auditReason,
            now);

        _context.AuditLogs.Add(auditLog);
        await _context.SaveChangesAsync();

        var issuerId = session.DispatchedBy ?? session.InitiatedBy;
        var issuerName = issuerId != Guid.Empty
            ? await _context.Users
                .AsNoTracking()
                .Where(u => u.UserId == issuerId)
                .Select(u => u.FullName)
                .FirstOrDefaultAsync()
            : null;
        var handoverNote = AuditLogHelper.TruncateSafe(
            $"Tiếp nhận bàn giao lô {session.SessionCode} (phiếu {session.Request.RequestCode}). KTV xuất kho: {issuerName ?? issuerId.ToString()}");

        foreach (var (bag, _) in bagChanges)
        {
            _context.BloodBagStatusLogs.Add(AuditLogHelper.CreateBagStatusLog(
                bag.BagId,
                BagStatus.RESERVED,
                BagStatus.ISSUED,
                userId,
                auditLog.LogId,
                handoverNote,
                now,
                reasonCode: "HANDOVER_RECEIVED"));
        }

        await _context.SaveChangesAsync();
    }

    public async Task<HandoverSessionDto> CancelHandoverSessionAsync(Guid sessionId, CancelHandoverSessionRequest? request, Guid userId, string? ipAddress)
    {
        await BloodRequestProcessing.EnsureActiveUserAsync(_context, userId, "Thông tin kỹ thuật viên hủy phiên không hợp lệ.");

        if (sessionId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã phiên bàn giao (sessionId) không hợp lệ.");
        }

        var cancelReason = request?.CancelReason?.Trim();
        if (!string.IsNullOrWhiteSpace(cancelReason) && cancelReason.Length > 255)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Lý do hủy phiên tối đa 255 ký tự.");
        }

        var now = DateTime.UtcNow;
        await BloodHandoverProcessing.ExpireOverdueSessionsAndClearTrackerAsync(_context, now);

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var session = await BloodHandoverProcessing.BuildSessionDetailQuery(_context)
            .FirstOrDefaultAsync(s => s.HandoverSessionId == sessionId);

        if (session == null || session.Request == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiên bàn giao #{sessionId}.");
        }

        if (session.Status == HandoverSessionStatus.RECEIVED)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Phiên bàn giao {session.SessionCode} đã xác nhận hoàn tất, không thể hủy.");
        }

        if (session.Status != HandoverSessionStatus.PREPARING && session.Status != HandoverSessionStatus.DISPATCHED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Phiên bàn giao {session.SessionCode} đang ở trạng thái '{session.Status}', chỉ có thể hủy phiên đang chuẩn bị (PREPARING) hoặc chờ nhận (DISPATCHED).");
        }

        var oldStatus = session.Status;
        session.Status = HandoverSessionStatus.CANCELLED;
        session.CancelledBy = userId;
        session.CancelledAt = now;
        session.CancelReason = string.IsNullOrWhiteSpace(cancelReason) ? null : cancelReason;

        _context.AuditLogs.Add(BloodHandoverProcessing.BuildAuditLog(
            "blood_handover_sessions",
            session.HandoverSessionId,
            ActionType.STATUS_CHANGE,
            new { status = oldStatus.ToString() },
            new
            {
                status = session.Status.ToString(),
                cancelledBy = userId,
                cancelledAt = now,
                cancelReason = session.CancelReason
            },
            userId,
            ipAddress,
            string.IsNullOrWhiteSpace(session.CancelReason)
                ? $"Hủy sớm phiên bàn giao {session.SessionCode}; giữ nguyên giữ chỗ RESERVED cho các túi máu."
                : $"Hủy sớm phiên bàn giao {session.SessionCode} ({session.CancelReason}); giữ nguyên giữ chỗ RESERVED.",
            now));

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return await BloodHandoverProcessing.LoadSessionDtoAsync(_context, session.HandoverSessionId, userId, now);
    }

    public async Task<TransfusionScanDto> ScanBloodBagForTransfusionAsync(string barcode, Guid userId)
    {
        var currentUser = await BloodRequestProcessing.LoadActiveUserAsync(_context, userId, "Thông tin người thực hiện không hợp lệ.");
        var (bag, allocation) = await BloodHandoverProcessing.LoadIssuedBagForTransfusionAsync(_context, barcode, currentUser, asNoTracking: true);
        return bag.ToTransfusionScanDto(allocation, userId, DateTime.UtcNow);
    }

    public async Task<ConfirmTransfusionResponse> ConfirmTransfusionAsync(ConfirmTransfusionRequest request, Guid userId, string? ipAddress)
    {
        var currentUser = await BloodRequestProcessing.LoadActiveUserAsync(_context, userId, "Thông tin người xác nhận truyền máu không hợp lệ.");

        var expectedPatientCode = request.ExpectedPatientCode?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(expectedPatientCode))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã người bệnh đối soát (expectedPatientCode) không được để trống.");
        }

        if (request.AllocationId.HasValue && request.AllocationId.Value == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã phân bổ (allocationId) không hợp lệ.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var (bag, allocation) = await BloodHandoverProcessing.LoadIssuedBagForTransfusionAsync(_context, request.Barcode, currentUser, asNoTracking: false);
        var now = DateTime.UtcNow;

        if (bag.ExpiredAt <= now)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Túi máu {bag.Barcode} đã hết hạn sử dụng vào {bag.ExpiredAt:dd/MM/yyyy HH:mm}, không được phép truyền cho người bệnh.");
        }

        if (request.AllocationId.HasValue && request.AllocationId.Value != allocation.AllocationId)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Mã phân bổ #{request.AllocationId.Value} không khớp với lượt cấp phát của túi máu {bag.Barcode}.");
        }

        if (!string.Equals(allocation.Request!.PatientCode, expectedPatientCode, StringComparison.OrdinalIgnoreCase))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Mã người bệnh đối soát '{expectedPatientCode}' không khớp với bệnh nhân trên phiếu {allocation.Request.RequestCode}.");
        }

        var hasPendingReturn = await _context.BloodReturns
            .AsNoTracking()
            .AnyAsync(r => r.AllocationId == allocation.AllocationId && r.FinalAction == ReturnFinalAction.PENDING_INSPECTION);

        if (hasPendingReturn)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Túi máu {bag.Barcode} đang có phiếu hoàn trả chờ kiểm định.");
        }

        bag.Status = BagStatus.TRANSFUSED;

        var auditLog = BloodHandoverProcessing.BuildAuditLog(
            "blood_bags",
            bag.BagId,
            ActionType.STATUS_CHANGE,
            new
            {
                bagStatus = BagStatus.ISSUED.ToString(),
                allocationId = allocation.AllocationId,
                requestCode = allocation.Request!.RequestCode
            },
            new
            {
                bagStatus = bag.Status.ToString(),
                allocationId = allocation.AllocationId,
                requestCode = allocation.Request.RequestCode,
                patientCode = allocation.Request.PatientCode,
                patientName = allocation.Request.PatientName,
                transfusedAt = now
            },
            userId,
            ipAddress,
            $"Lâm sàng xác nhận bắt đầu truyền máu túi {bag.Barcode} cho người bệnh {allocation.Request.PatientName} ({allocation.Request.PatientCode}).",
            now);

        _context.AuditLogs.Add(auditLog);
        await _context.SaveChangesAsync();

        _context.BloodBagStatusLogs.Add(new BloodBagStatusLog
        {
            BagId = bag.BagId,
            FromStatus = BagStatus.ISSUED,
            ToStatus = BagStatus.TRANSFUSED,
            PerformedById = userId,
            AuditLogId = auditLog.LogId,
            Notes = $"Xác nhận truyền máu tại giường cho người bệnh {allocation.Request.PatientName} ({allocation.Request.PatientCode}) - Phiếu {allocation.Request.RequestCode}",
            CreatedAt = now
        });

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return bag.ToConfirmTransfusionResponse(allocation, currentUser, now);
    }

    public async Task<List<ReservedHandoverRequestDto>> GetReservedRequestsForHandoverAsync(string? search, string? urgencyLevel)
    {
        var now = DateTime.UtcNow;
        await BloodHandoverProcessing.ExpireOverdueSessionsAndClearTrackerAsync(_context, now);

        UrgencyLevel? parsedUrgency = null;
        if (!string.IsNullOrWhiteSpace(urgencyLevel))
        {
            if (!Enum.TryParse<UrgencyLevel>(urgencyLevel.Trim(), true, out var urgency))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Mức độ khẩn cấp '{urgencyLevel}' không hợp lệ.");
            }
            parsedUrgency = urgency;
        }

        var allocationsQuery = _context.BloodAllocations
            .AsNoTracking()
            .Include(a => a.ReservedByUser)
            .Include(a => a.Crossmatch)
            .Include(a => a.Bag)
                .ThenInclude(b => b!.ComponentType)
            .Include(a => a.Bag)
                .ThenInclude(b => b!.Location)
            .Include(a => a.Request)
                .ThenInclude(r => r!.Doctor)
                    .ThenInclude(d => d!.Department)
            .Include(a => a.Request)
                .ThenInclude(r => r!.Items)
            .Where(a =>
                a.Status == AllocationStatus.RESERVED &&
                a.Bag != null &&
                a.Bag.Status == BagStatus.RESERVED &&
                a.Request != null &&
                (a.Request.Status == RequestStatus.PENDING || a.Request.Status == RequestStatus.READY));

        if (parsedUrgency.HasValue)
        {
            allocationsQuery = allocationsQuery.Where(a => a.Request!.UrgencyLevel == parsedUrgency.Value);
        }

        var allocations = await allocationsQuery.ToListAsync();

        var allocationIds = allocations.Select(a => a.AllocationId).ToList();
        var pendingSessionItems = allocationIds.Count == 0
            ? new Dictionary<Guid, (Guid SessionId, string SessionCode)>()
            : await _context.BloodHandoverSessionItems
                .AsNoTracking()
                .Include(i => i.HandoverSession)
                .Where(i =>
                    allocationIds.Contains(i.AllocationId) &&
                    i.HandoverSession != null &&
                    (i.HandoverSession.Status == HandoverSessionStatus.PREPARING ||
                     i.HandoverSession.Status == HandoverSessionStatus.DISPATCHED) &&
                    i.HandoverSession.ExpiresAt > now)
                .ToDictionaryAsync(
                    i => i.AllocationId,
                    i => (i.HandoverSessionId, i.HandoverSession!.SessionCode));

        var keyword = search?.Trim();

        return allocations
            .GroupBy(a => a.RequestId)
            .Select(group =>
            {
                var req = group.First().Request!;
                var bags = group
                    .OrderBy(a => a.Bag!.ExpiredAt)
                    .ThenBy(a => a.BagId)
                    .Select(a => a.ToReservedHandoverBagDto(
                        pendingSessionItems.TryGetValue(a.AllocationId, out var sessionInfo) ? sessionInfo : null,
                        now))
                    .ToList();

                var inPendingCount = bags.Count(b => b.ActiveSessionId.HasValue);

                return new ReservedHandoverRequestDto
                {
                    RequestId = req.RequestId,
                    RequestCode = req.RequestCode,
                    RequestStatus = req.Status,
                    UrgencyLevel = req.UrgencyLevel,
                    IssuanceMode = req.IssuanceMode,
                    IssuanceModeText = BloodRequestMappings.FormatIssuanceModeText(req.IssuanceMode),
                    PatientCode = req.PatientCode,
                    PatientName = req.PatientName,
                    PatientBloodType = BloodCompatibilityRules.FormatBloodGroup(req.PatientBloodType, req.PatientRh),
                    DepartmentName = req.Doctor?.Department?.DepartmentName,
                    DoctorName = req.Doctor?.FullName,
                    CreatedAt = req.CreatedAt,
                    TotalReservedBags = bags.Count,
                    TotalReservedVolumeMl = bags.Sum(b => b.VolumeMl),
                    TotalRequestedVolumeMl = req.Items.Sum(i => i.RequestedVolumeMl),
                    ReadyForSessionCount = bags.Count - inPendingCount,
                    InPendingSessionCount = inPendingCount,
                    Bags = bags
                };
            })
            .Where(dto => string.IsNullOrWhiteSpace(keyword) ||
                dto.RequestCode.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                dto.PatientCode.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                dto.PatientName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                (dto.DepartmentName?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false) ||
                dto.Bags.Any(b => b.Barcode.Contains(keyword, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(dto => BloodCompatibilityRules.GetUrgencyRank(dto.UrgencyLevel))
            .ThenBy(dto => dto.CreatedAt)
            .ThenBy(dto => dto.RequestId)
            .ToList();
    }

    public async Task<PagedResult<IssuedHandoverBagDto>> GetIssuedHandoverBagsAsync(IssuedHandoverBagFilterDto filter)
    {
        BloodRequestProcessing.ValidatePagination(filter.PageNumber, filter.PageSize);

        var targetStatus = BagStatus.ISSUED;
        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            if (!Enum.TryParse<BagStatus>(filter.Status.Trim(), true, out var parsedStatus) ||
                (parsedStatus != BagStatus.ISSUED && parsedStatus != BagStatus.TRANSFUSED))
            {
                throw new HttpException(StatusCodes.Status400BadRequest,
                    $"Trạng thái túi bàn giao '{filter.Status}' không hợp lệ (chỉ hỗ trợ ISSUED hoặc TRANSFUSED).");
            }
            targetStatus = parsedStatus;
        }

        ComponentCode? componentFilter = null;
        if (!string.IsNullOrWhiteSpace(filter.ComponentType))
        {
            if (!Enum.TryParse<ComponentCode>(filter.ComponentType.Trim(), true, out var parsedComp))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Mã chế phẩm '{filter.ComponentType}' không hợp lệ.");
            }
            componentFilter = parsedComp;
        }

        BloodType? bloodTypeFilter = null;
        if (!string.IsNullOrWhiteSpace(filter.BloodType))
        {
            if (!Enum.TryParse<BloodType>(filter.BloodType.Trim(), true, out var parsedBt))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Nhóm máu ABO '{filter.BloodType}' không hợp lệ.");
            }
            bloodTypeFilter = parsedBt;
        }

        RhFactor? rhFilter = null;
        if (!string.IsNullOrWhiteSpace(filter.RhFactor))
        {
            if (!Enum.TryParse<RhFactor>(filter.RhFactor.Trim(), true, out var parsedRh))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Yếu tố Rh '{filter.RhFactor}' không hợp lệ.");
            }
            rhFilter = parsedRh;
        }

        var query = _context.BloodAllocations
            .AsNoTracking()
            .Include(a => a.Bag)
                .ThenInclude(b => b!.ComponentType)
            .Include(a => a.Request)
                .ThenInclude(r => r!.Doctor)
                    .ThenInclude(d => d!.Department)
            .Include(a => a.IssuedByUser)
            .Include(a => a.ReceivedByUser)
            .Where(a =>
                (a.Status == AllocationStatus.COMPLETED || a.Status == AllocationStatus.ISSUED) &&
                a.Bag != null &&
                a.Bag.Status == targetStatus &&
                a.Request != null);

        if (componentFilter.HasValue)
        {
            var comp = componentFilter.Value;
            query = query.Where(a => a.Bag!.ComponentType != null && a.Bag.ComponentType.TypeCode == comp);
        }

        if (bloodTypeFilter.HasValue)
        {
            var bt = bloodTypeFilter.Value;
            query = query.Where(a => a.Bag!.BloodType == bt);
        }

        if (rhFilter.HasValue)
        {
            var rh = rhFilter.Value;
            query = query.Where(a => a.Bag!.RhFactor == rh);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var kw = filter.Search.Trim();
            query = query.Where(a =>
                EF.Functions.ILike(a.Bag!.Barcode, $"%{kw}%") ||
                EF.Functions.ILike(a.Request!.RequestCode, $"%{kw}%") ||
                EF.Functions.ILike(a.Request.PatientCode, $"%{kw}%") ||
                EF.Functions.ILike(a.Request.PatientName, $"%{kw}%"));
        }

        var totalCount = await query.CountAsync();
        var records = await query
            .OrderByDescending(a => a.IssuedAt ?? a.ReservedAt)
            .ThenByDescending(a => a.AllocationId)
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        var items = records.Select(a =>
        {
            var bag = a.Bag!;
            var req = a.Request!;
            return new IssuedHandoverBagDto
            {
                BagId = bag.BagId,
                Barcode = bag.Barcode,
                BloodGroup = BloodCompatibilityRules.FormatBloodGroup(bag.BloodType, bag.RhFactor),
                ComponentTypeCode = bag.ComponentType?.TypeCode.ToString() ?? string.Empty,
                ComponentTypeName = bag.ComponentType?.TypeName ?? string.Empty,
                VolumeMl = bag.VolumeMl,
                CollectedAt = bag.CollectedAt,
                ExpiredAt = bag.ExpiredAt,
                Status = bag.Status.ToString(),
                RequestId = req.RequestId,
                RequestCode = req.RequestCode,
                PatientCode = req.PatientCode,
                PatientName = req.PatientName,
                DepartmentName = req.Doctor?.Department?.DepartmentName,
                IssuedByName = a.IssuedByUser?.FullName,
                IssuedAt = a.IssuedAt,
                ReceivedByName = a.ReceivedByUser?.FullName
            };
        }).ToList();

        return new PagedResult<IssuedHandoverBagDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = filter.PageNumber,
            PageSize = filter.PageSize
        };
    }

    private async Task NotifyHandoverDispatchedAsync(HandoverNotificationPayload payload)
    {
        if (_notificationService == null)
        {
            return;
        }

        try
        {
            var departmentId = payload.DepartmentId;
            if (!departmentId.HasValue && payload.DoctorId.HasValue && payload.DoctorId.Value != Guid.Empty)
            {
                departmentId = await _context.Users
                    .AsNoTracking()
                    .Where(u => u.UserId == payload.DoctorId.Value)
                    .Select(u => (Guid?)u.DepartmentId)
                    .FirstOrDefaultAsync();
            }

            var isEmergency = payload.UrgencyLevel == UrgencyLevel.EMERGENCY;
            var title = isEmergency
                ? $"[CẤP CỨU] Lô bàn giao {payload.SessionCode} chờ nhận ngay"
                : $"Lô bàn giao {payload.SessionCode} sẵn sàng nhận tại quầy";

            var content = $"Ngân hàng máu vừa xuất lô {payload.SessionCode} gồm {payload.BagCount} túi máu cho phiếu {payload.RequestCode} (BN: {payload.PatientName}). Vui lòng cử điều dưỡng xuống quét nhận trong vòng {payload.TimeoutMinutes} phút.";

            await _notificationService.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                Title: title,
                Content: content,
                NotificationType: "HANDOVER_SESSION_CREATED",
                SourceModule: "Clinical",
                UserIds: payload.DoctorId.HasValue && payload.DoctorId.Value != Guid.Empty ? new[] { payload.DoctorId.Value } : null,
                PermissionCode: "BLOOD_HANDOVER_EDIT",
                DepartmentId: departmentId,
                SourceEventId: payload.SessionId,
                DeduplicationKeyPrefix: $"handover-dispatched:{payload.SessionId}",
                ResourceType: "HANDOVER_SESSION",
                ResourceId: payload.SessionId,
                ActionPath: $"/clinical/handovers/{payload.SessionId}",
                Priority: isEmergency ? NotificationPriority.Critical : NotificationPriority.Normal,
                ExpiresAtUtc: payload.ExpiresAtUtc,
                EnqueueEmail: isEmergency,
                EmailCategoryLabel: isEmergency ? "Bàn giao máu Cấp cứu" : "Bàn giao máu",
                EmailCtaLabel: "Mở màn hình nhận bàn giao",
                RequiresAck: isEmergency));
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Không thể gửi thông báo xuất lô bàn giao {SessionCode}.", payload.SessionCode);
        }
    }

    private sealed record HandoverNotificationPayload(
        Guid SessionId,
        string SessionCode,
        Guid RequestId,
        string RequestCode,
        string PatientName,
        UrgencyLevel UrgencyLevel,
        Guid? DoctorId,
        Guid? DepartmentId,
        int BagCount,
        int TimeoutMinutes,
        DateTime ExpiresAtUtc);
}
