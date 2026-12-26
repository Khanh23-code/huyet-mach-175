using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.SharedKernel.Common;

public enum AllocationVolumeSeverity
{
    Optimal,
    PartialWarning,
    ExcessWarning,
    HighExcessWarning,
    HardBlock
}

public sealed record AllocationVolumeEvaluation(
    AllocationVolumeSeverity Severity,
    int RequestedVolumeMl,
    int TotalAllocatedVolumeMl,
    int DeltaVolumeMl,
    decimal DeviationPercent,
    decimal MinFulfillmentRatio,
    decimal MaxOptimalRatio,
    bool RequiresReason,
    bool IsHardBlocked,
    bool CanEmergencyOverride,
    bool CanConfirmWithinTolerance,
    string? BlockCode,
    string Message);

public static class BloodVolumeAllocationPolicy
{
    public const int MinRequestedVolumeMl = 50;
    public const int MaxRequestedVolumeMl = 5000;

    public const int PediatricRequestThresholdMl = 150;
    public const int PediatricDisallowedBagVolumeMl = 250;

    public const decimal StandardMinFulfillmentRatio = 0.90m;
    public const decimal StandardMaxOptimalRatio = 1.15m;

    public const decimal PlateletMinFulfillmentRatio = 0.85m;
    public const decimal PlateletMaxOptimalRatio = 1.20m;

    public const decimal HighExcessRatio = 1.30m;
    public const int HighExcessDeltaMl = 150;

    public const decimal HandoverExcessWarningRatio = 1.15m;

    public static int ResolveStandardBagVolumeMl(ComponentCode? componentCode) => componentCode switch
    {
        ComponentCode.WB => 350,
        ComponentCode.PRBC => 250,
        ComponentCode.FFP => 200,
        ComponentCode.PLT => 150,
        _ => 250
    };

    public static int EstimateUnits(int requestedVolumeMl, ComponentCode? componentCode)
    {
        if (requestedVolumeMl <= 0)
        {
            return 1;
        }

        var standardMl = ResolveStandardBagVolumeMl(componentCode);
        return Math.Max(1, (int)Math.Ceiling((decimal)requestedVolumeMl / standardMl));
    }

    public static (decimal MinRatio, decimal MaxOptimalRatio) GetToleranceBand(ComponentCode? componentCode)
    {
        return componentCode == ComponentCode.PLT
            ? (PlateletMinFulfillmentRatio, PlateletMaxOptimalRatio)
            : (StandardMinFulfillmentRatio, StandardMaxOptimalRatio);
    }

    public static bool IsWithinToleranceBand(int allocatedVolumeMl, int requestedVolumeMl, ComponentCode? componentCode)
    {
        if (requestedVolumeMl <= 0 || allocatedVolumeMl <= 0)
        {
            return false;
        }

        var (minRatio, _) = GetToleranceBand(componentCode);
        var ratio = (decimal)allocatedVolumeMl / requestedVolumeMl;
        return ratio >= minRatio;
    }

    public static bool IsItemFulfilled(BloodRequestItem item, ComponentCode? componentCode = null)
    {
        var effectiveCode = componentCode ?? item.ComponentType?.TypeCode;
        if (item.RequestedVolumeMl <= 0)
        {
            return item.AllocatedUnits >= item.RequestedUnits;
        }

        if (item.AllocatedVolumeMl >= item.RequestedVolumeMl)
        {
            return true;
        }

        return item.IsFulfilledWithinTolerance &&
               IsWithinToleranceBand(item.AllocatedVolumeMl, item.RequestedVolumeMl, effectiveCode);
    }

    public static AllocationVolumeEvaluation EvaluateAllocation(
        int requestedVolumeMl,
        int existingAllocatedVolumeMl,
        IReadOnlyList<int> newlySelectedBagVolumes,
        ComponentCode? componentCode,
        UrgencyLevel urgencyLevel)
    {
        var addedVolumeMl = newlySelectedBagVolumes.Sum();
        var totalAllocatedVolumeMl = existingAllocatedVolumeMl + addedVolumeMl;
        var deltaVolumeMl = totalAllocatedVolumeMl - requestedVolumeMl;
        var ratio = requestedVolumeMl > 0
            ? (decimal)totalAllocatedVolumeMl / requestedVolumeMl
            : 1m;
        var deviationPercent = Math.Round((ratio - 1m) * 100m, 1, MidpointRounding.AwayFromZero);

        var (minRatio, maxOptimalRatio) = GetToleranceBand(componentCode);
        var canEmergencyOverride = urgencyLevel == UrgencyLevel.EMERGENCY;

        // Tầng 1a — Chặn chọn dư nguyên 1 túi vô ích: bỏ túi nhỏ nhất trong nhóm vừa chọn mà tổng vẫn >= yêu cầu.
        if (newlySelectedBagVolumes.Count > 0 && totalAllocatedVolumeMl > requestedVolumeMl)
        {
            var smallestNewBag = newlySelectedBagVolumes.Min();
            if (totalAllocatedVolumeMl - smallestNewBag >= requestedVolumeMl)
            {
                return new AllocationVolumeEvaluation(
                    Severity: AllocationVolumeSeverity.HardBlock,
                    RequestedVolumeMl: requestedVolumeMl,
                    TotalAllocatedVolumeMl: totalAllocatedVolumeMl,
                    DeltaVolumeMl: deltaVolumeMl,
                    DeviationPercent: deviationPercent,
                    MinFulfillmentRatio: minRatio,
                    MaxOptimalRatio: maxOptimalRatio,
                    RequiresReason: true,
                    IsHardBlocked: true,
                    CanEmergencyOverride: canEmergencyOverride,
                    CanConfirmWithinTolerance: false,
                    BlockCode: "REDUNDANT_BAG",
                    Message: $"Tập túi đang chọn ({totalAllocatedVolumeMl} ml) bị dư ít nhất 1 túi không cần thiết so với yêu cầu {requestedVolumeMl} ml (bỏ bớt túi {smallestNewBag} ml vẫn còn {totalAllocatedVolumeMl - smallestNewBag} ml ≥ {requestedVolumeMl} ml). Vui lòng bỏ bớt túi thừa.");
            }
        }

        // Tầng 1b — Chặn lệch cỡ túi nguy hiểm cho yêu cầu nhỏ (Nhi khoa <= 150 ml nhưng chọn túi >= 250 ml).
        if (requestedVolumeMl <= PediatricRequestThresholdMl &&
            newlySelectedBagVolumes.Any(v => v >= PediatricDisallowedBagVolumeMl))
        {
            var largestBag = newlySelectedBagVolumes.Max();
            return new AllocationVolumeEvaluation(
                Severity: AllocationVolumeSeverity.HardBlock,
                RequestedVolumeMl: requestedVolumeMl,
                TotalAllocatedVolumeMl: totalAllocatedVolumeMl,
                DeltaVolumeMl: deltaVolumeMl,
                DeviationPercent: deviationPercent,
                MinFulfillmentRatio: minRatio,
                MaxOptimalRatio: maxOptimalRatio,
                RequiresReason: true,
                IsHardBlocked: true,
                CanEmergencyOverride: canEmergencyOverride,
                CanConfirmWithinTolerance: false,
                BlockCode: "PEDIATRIC_BAG_OVERSIZE",
                Message: $"Yêu cầu thể tích nhỏ ({requestedVolumeMl} ml - nghi ngờ đối tượng nhi khoa) không được chọn túi cỡ người lớn ({largestBag} ml ≥ {PediatricDisallowedBagVolumeMl} ml) để phòng quá tải tuần hoàn (TACO). Vui lòng chọn túi thể tích nhỏ hơn.");
        }

        // Tầng 2a — Thừa ngoài biên độ chuẩn (> 115%, riêng PLT > 120%).
        if (ratio > maxOptimalRatio)
        {
            var isHighExcess = ratio >= HighExcessRatio || deltaVolumeMl >= HighExcessDeltaMl;
            var severity = isHighExcess
                ? AllocationVolumeSeverity.HighExcessWarning
                : AllocationVolumeSeverity.ExcessWarning;

            var message = isHighExcess
                ? $"Tổng thể tích chọn ({totalAllocatedVolumeMl} ml) vượt +{deltaVolumeMl} ml (+{deviationPercent:0.#}%) so với yêu cầu {requestedVolumeMl} ml. Khuyến nghị: ưu tiên túi cỡ nhỏ hơn nếu kho có, hoặc giữ/xuất trước 1 túi và giữ túi còn lại tại tủ kho để tránh lãng phí và quá tải tuần hoàn (TACO)."
                : $"Tổng thể tích chọn ({totalAllocatedVolumeMl} ml) vượt +{deltaVolumeMl} ml (+{deviationPercent:0.#}%) so với yêu cầu {requestedVolumeMl} ml. Vui lòng xác nhận lý do chọn túi lớn hơn quy cách chuẩn.";

            return new AllocationVolumeEvaluation(
                Severity: severity,
                RequestedVolumeMl: requestedVolumeMl,
                TotalAllocatedVolumeMl: totalAllocatedVolumeMl,
                DeltaVolumeMl: deltaVolumeMl,
                DeviationPercent: deviationPercent,
                MinFulfillmentRatio: minRatio,
                MaxOptimalRatio: maxOptimalRatio,
                RequiresReason: true,
                IsHardBlocked: false,
                CanEmergencyOverride: false,
                CanConfirmWithinTolerance: false,
                BlockCode: null,
                Message: message);
        }

        // Tầng 2b — Giữ chỗ từng phần / thiếu (< 90%, riêng PLT < 85%).
        if (ratio < minRatio)
        {
            var missingMl = requestedVolumeMl - totalAllocatedVolumeMl;
            return new AllocationVolumeEvaluation(
                Severity: AllocationVolumeSeverity.PartialWarning,
                RequestedVolumeMl: requestedVolumeMl,
                TotalAllocatedVolumeMl: totalAllocatedVolumeMl,
                DeltaVolumeMl: deltaVolumeMl,
                DeviationPercent: deviationPercent,
                MinFulfillmentRatio: minRatio,
                MaxOptimalRatio: maxOptimalRatio,
                RequiresReason: true,
                IsHardBlocked: false,
                CanEmergencyOverride: false,
                CanConfirmWithinTolerance: false,
                BlockCode: null,
                Message: $"Giữ chỗ từng phần ({totalAllocatedVolumeMl} / {requestedVolumeMl} ml, còn thiếu {missingMl} ml). Phiếu vẫn giữ trạng thái PENDING để bổ sung sau hoặc mở lô bàn giao trước đợt 1.");
        }

        // Đạt chuẩn (90%–115%, riêng PLT 85%–120%).
        var canConfirmWithinTolerance = totalAllocatedVolumeMl < requestedVolumeMl;
        var optimalMessage = deltaVolumeMl == 0
            ? $"Khớp chính xác 100% thể tích yêu cầu ({totalAllocatedVolumeMl} ml)."
            : deltaVolumeMl > 0
                ? $"Đạt chuẩn theo quy cách túi kín (+{deltaVolumeMl} ml / +{deviationPercent:0.#}%)."
                : $"Trong biên độ chấp nhận theo quy cách túi kín ({totalAllocatedVolumeMl} / {requestedVolumeMl} ml, lệch {deltaVolumeMl} ml). Có thể chốt đủ hoặc giữ bổ sung thêm.";

        return new AllocationVolumeEvaluation(
            Severity: AllocationVolumeSeverity.Optimal,
            RequestedVolumeMl: requestedVolumeMl,
            TotalAllocatedVolumeMl: totalAllocatedVolumeMl,
            DeltaVolumeMl: deltaVolumeMl,
            DeviationPercent: deviationPercent,
            MinFulfillmentRatio: minRatio,
            MaxOptimalRatio: maxOptimalRatio,
            RequiresReason: false,
            IsHardBlocked: false,
            CanEmergencyOverride: false,
            CanConfirmWithinTolerance: canConfirmWithinTolerance,
            BlockCode: null,
            Message: optimalMessage);
    }

    public static (bool IsWarning, string? WarningMessage) EvaluateHandoverDispatchVolume(
        int dispatchVolumeMl,
        int requestTotalRequestedVolumeMl,
        int bagCount)
    {
        if (requestTotalRequestedVolumeMl <= 0 || dispatchVolumeMl <= 0)
        {
            return (false, null);
        }

        var ratio = (decimal)dispatchVolumeMl / requestTotalRequestedVolumeMl;
        if (ratio <= HandoverExcessWarningRatio)
        {
            return (false, null);
        }

        var deltaMl = dispatchVolumeMl - requestTotalRequestedVolumeMl;
        var excessPercent = Math.Round((ratio - 1m) * 100m, 1, MidpointRounding.AwayFromZero);
        var suggestion = bagCount > 1
            ? " Khuyến nghị chỉ quét xuất trước 1 phần bằng chức năng 'Chốt xuất một phần' và giữ túi còn lại tại tủ kho để tránh hủy máu quá 30 phút ngoài tủ lạnh."
            : " Vui lòng kiểm tra lại chỉ định lâm sàng trước khi bàn giao.";

        return (
            true,
            $"Tổng thể tích lô xuất ({dispatchVolumeMl} ml) vượt +{deltaMl} ml (+{excessPercent:0.#}%) so với tổng yêu cầu của phiếu ({requestTotalRequestedVolumeMl} ml).{suggestion}");
    }
}
