using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;

namespace HuyetMach175.Modules.Inventory.Mappings;

public sealed record BloodBagUnlockContext(
    bool HasActiveDisposal,
    bool HasFailedOrPositiveLabTest,
    bool HasPassedLabTest,
    bool HasDiscardReturn,
    bool HasPendingReturnInspection,
    bool IsExternalBag,
    bool IsConfirmatoryTyped = false,
    bool IsTtiBlocked = false)
{
    public static readonly BloodBagUnlockContext Empty = new(false, false, false, false, false, false, false, false);

    public string? GetUnlockBlockReason(BagStatus? targetStatus = null)
    {
        if (HasActiveDisposal)
        {
            return "Túi máu đang nằm trong một biên bản tiêu hủy đang chờ xử lý. Vui lòng hoàn tất hoặc rút biên bản tiêu hủy trước khi mở khóa.";
        }

        if (IsTtiBlocked || HasFailedOrPositiveLabTest)
        {
            return "Túi máu có kết quả xét nghiệm sàng lọc KHÔNG ĐẠT hoặc dương tính tác nhân truyền nhiễm. Tuyệt đối cấm mở khóa; bắt buộc lập biên bản tiêu hủy.";
        }

        if (HasDiscardReturn)
        {
            return "Túi máu đã bị kiểm định hoàn trả kết luận TIÊU HỦY. Tuyệt đối cấm mở khóa; bắt buộc lập biên bản tiêu hủy.";
        }

        if (HasPendingReturnInspection)
        {
            return "Túi máu đang nằm trong phiếu hoàn trả chờ kiểm định. Vui lòng xử lý qua màn hình Kiểm định hoàn trả thay vì mở khóa thủ công.";
        }

        if (targetStatus == BagStatus.AVAILABLE)
        {
            if (IsExternalBag && !IsConfirmatoryTyped)
            {
                return "Túi máu nguồn ngoài chưa hoàn tất định nhóm máu xác nhận lại khớp nhãn gốc, chưa thể mở khóa đưa vào kho sẵn sàng.";
            }

            if (!HasPassedLabTest && !IsExternalBag)
            {
                return "Túi máu chưa có kết quả xét nghiệm sàng lọc ĐẠT đã được phê duyệt, không thể mở khóa trực tiếp sang Sẵn sàng. Chỉ có thể chuyển về Chờ xét nghiệm.";
            }
        }

        return null;
    }

    public bool CanUnlock => GetUnlockBlockReason() == null;
    public bool CanUnlockToAvailable => GetUnlockBlockReason(BagStatus.AVAILABLE) == null;
}

public static class BloodBagTransitionRules
{
    public static void ValidateTransition(
        BloodBag bag,
        BagStatus targetStatus,
        BloodBagUnlockContext unlockContext,
        string? notes,
        DateTime now)
    {
        // Chốt chặn 1: Xét nghiệm đạt (TESTED_PASSED) bắt buộc từ lab-tests
        if (targetStatus == BagStatus.TESTED_PASSED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                "Không thể chuyển trạng thái sang TESTED_PASSED thủ công. Trạng thái này bắt buộc phải được kích hoạt tự động sau khi hoàn tất quy trình xét nghiệm an toàn truyền máu (/api/lab-tests).");
        }

        // Chốt chặn 2: Điều chế (PROCESSED) bắt buộc từ blood-processing
        if (targetStatus == BagStatus.PROCESSED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                "Không thể chuyển trạng thái sang PROCESSED thủ công. Vui lòng thực hiện nghiệp vụ này tại màn hình Điều chế chế phẩm (/api/blood-processing/separate).");
        }

        // Chốt chặn 3: Không cho về lại NEWLY_COLLECTED
        if (targetStatus == BagStatus.NEWLY_COLLECTED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                "Không thể chuyển ngược trạng thái về NEWLY_COLLECTED (Mới thu gom).");
        }

        // Chốt chặn 4: Terminal States (DISCARDED, TRANSFUSED, PROCESSED) — cấm tuyệt đối mọi chuyển đổi
        if (bag.Status == BagStatus.DISCARDED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                "Túi máu đã bị tiêu hủy (DISCARDED), không thể thực hiện bất kỳ thao tác chuyển trạng thái nào.");
        }

        if (bag.Status == BagStatus.TRANSFUSED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                "Túi máu đã được truyền cho bệnh nhân (TRANSFUSED), không thể thay đổi trạng thái.");
        }

        if (bag.Status == BagStatus.PROCESSED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                "Túi máu gốc đã được điều chế tách thành phần (PROCESSED), đây là trạng thái kết thúc của túi mẹ và không thể thay đổi.");
        }

        // Chốt chặn 5: Khóa chuyển tay đối với túi đang ISSUED hoặc RESERVED (tránh phá vỡ 1:1 Lock & luồng Lâm sàng)
        if (bag.Status == BagStatus.ISSUED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                "Không thể chuyển trạng thái thủ công đối với túi máu đang ở trạng thái Đã xuất kho (ISSUED). Mọi thay đổi phải thực hiện qua luồng Xác nhận truyền máu hoặc Hoàn trả từ Lâm sàng.");
        }

        if (bag.Status == BagStatus.RESERVED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                "Không thể chuyển trạng thái thủ công đối với túi máu đang được Đặt giữ (RESERVED). Vui lòng thao tác qua luồng Điều phối / Bàn giao hoặc hủy đặt giữ trên phiếu yêu cầu.");
        }

        // Chốt chặn 6: Túi đã hết hạn sử dụng không được cập nhật trạng thái thủ công ở bất kỳ đích nào.
        // Chỉ được xử lý qua quy trình lập biên bản tiêu hủy (BloodDisposalsService không đi qua hàm này).
        if (bag.ExpiredAt <= now)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Túi máu đã hết hạn sử dụng vào lúc {VietnamClock.ConvertUtcToVietnam(bag.ExpiredAt):dd/MM/yyyy HH:mm} (giờ Việt Nam). " +
                "Không thể cập nhật trạng thái thủ công. Vui lòng xử lý qua quy trình lập biên bản tiêu hủy.");
        }

        // Chốt chặn 7: Trùng trạng thái
        if (bag.Status == targetStatus)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Túi máu hiện tại đã ở trạng thái '{BloodBagMappings.FormatLifecycleStatusLabel(bag.Status)}' ({bag.Status}).");
        }

        // Chốt chặn 8: No-Resurrection Guard khi mở khóa từ LOCKED
        if (bag.Status == BagStatus.LOCKED)
        {
            var blockReason = unlockContext.GetUnlockBlockReason(targetStatus);
            if (blockReason != null)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, blockReason);
            }

            if (string.IsNullOrWhiteSpace(notes))
            {
                throw new HttpException(StatusCodes.Status400BadRequest,
                    "Bắt buộc nhập ghi chú (lý do thẩm định) khi mở khóa túi máu từ trạng thái Tạm khóa (LOCKED).");
            }
        }

        // Chốt chặn 8b: Túi nguồn ngoài phải hoàn tất định nhóm xác nhận lại trước khi vào kho sẵn sàng
        if (targetStatus == BagStatus.AVAILABLE &&
            (bag.IsExternal || !string.IsNullOrWhiteSpace(bag.ExternalUnitName)) &&
            !bag.IsConfirmatoryTyped)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                "Túi máu nguồn ngoài chưa hoàn tất bước Định nhóm máu xác nhận lại khớp nhãn gốc, không thể đưa vào kho sẵn sàng.");
        }

        // Chốt chặn 9: State Machine whitelist (không wildcard, không đường vòng cấp phát)
        bool isValid = (bag.Status, targetStatus) switch
        {
            (BagStatus.NEWLY_COLLECTED, BagStatus.READY_TESTING) => true,
            (BagStatus.NEWLY_COLLECTED, BagStatus.LOCKED) => true,
            (BagStatus.READY_TESTING, BagStatus.LOCKED) => true,
            (BagStatus.TESTED_PASSED, BagStatus.AVAILABLE) => true,
            (BagStatus.TESTED_PASSED, BagStatus.LOCKED) => true,
            (BagStatus.AVAILABLE, BagStatus.LOCKED) => true,
            (BagStatus.LOCKED, BagStatus.AVAILABLE) => true,
            (BagStatus.LOCKED, BagStatus.READY_TESTING) => true,
            _ => false
        };

        if (!isValid)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Chuyển đổi trạng thái không hợp lệ từ '{BloodBagMappings.FormatLifecycleStatusLabel(bag.Status)}' sang '{BloodBagMappings.FormatLifecycleStatusLabel(targetStatus)}'.");
        }
    }
}