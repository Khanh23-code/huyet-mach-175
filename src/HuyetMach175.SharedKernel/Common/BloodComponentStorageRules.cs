using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.SharedKernel.Common;

public static class BloodComponentStorageRules
{
    public static readonly BagStatus[] ActiveStorageStatuses =
    {
        BagStatus.NEWLY_COLLECTED,
        BagStatus.READY_TESTING,
        BagStatus.TESTED_PASSED,
        BagStatus.AVAILABLE,
        BagStatus.RESERVED,
        BagStatus.LOCKED
    };

    public static bool IsStorageSuitable(BloodComponentType? componentType, decimal targetTemperature)
    {
        if (componentType != null && HasConfiguredTempRange(componentType))
        {
            return targetTemperature >= componentType.MinTemp && targetTemperature <= componentType.MaxTemp;
        }

        return IsStorageSuitable(componentType?.TypeCode ?? ComponentCode.WB, targetTemperature);
    }

    public static string StorageHint(BloodComponentType? componentType)
    {
        if (componentType != null && HasConfiguredTempRange(componentType))
        {
            return $"{componentType.MinTemp:0.#}°C đến {componentType.MaxTemp:0.#}°C";
        }

        return StorageHint(componentType?.TypeCode ?? ComponentCode.WB);
    }

    public static bool IsStorageSuitable(ComponentCode code, decimal targetTemperature) => code switch
    {
        ComponentCode.WB or ComponentCode.PRBC => targetTemperature is >= 2m and <= 6m,
        ComponentCode.FFP => targetTemperature <= -25m,
        ComponentCode.PLT => targetTemperature is >= 20m and <= 24m,
        _ => true
    };

    public static string StorageHint(ComponentCode code) => code switch
    {
        ComponentCode.WB or ComponentCode.PRBC => "2°C đến 6°C",
        ComponentCode.FFP => "-25°C hoặc thấp hơn",
        ComponentCode.PLT => "20°C đến 24°C",
        _ => string.Empty
    };

    public static StorageZone? GetRequiredZone(BagStatus status) => status switch
    {
        BagStatus.NEWLY_COLLECTED or BagStatus.READY_TESTING or BagStatus.TESTED_PASSED => StorageZone.QUARANTINE,
        BagStatus.AVAILABLE or BagStatus.RESERVED => StorageZone.RELEASED,
        BagStatus.LOCKED => StorageZone.DISPOSAL_HOLD,
        _ => null
    };

    public static bool IsZoneCompatibleWithStatus(StorageZone zone, BagStatus status) => zone switch
    {
        StorageZone.QUARANTINE => status is BagStatus.NEWLY_COLLECTED or BagStatus.READY_TESTING or BagStatus.TESTED_PASSED,
        StorageZone.RELEASED => status is BagStatus.AVAILABLE or BagStatus.RESERVED,
        StorageZone.DISPOSAL_HOLD => status == BagStatus.LOCKED,
        _ => false
    };

    /// <summary>
    /// Cho phép giữ tạm túi đang LOCKED do sự cố chuỗi lạnh (chưa hết hạn, không TTI+) tại tủ Biệt trữ đúng dải nhiệt
    /// trong lúc chờ Hội đồng/Trưởng khoa thẩm định từng túi (trạng thái vẫn giữ chặt là LOCKED).
    /// </summary>
    public static bool CanHoldLockedBagInQuarantine(BloodBag bag, DateTime nowUtc) =>
        bag.Status == BagStatus.LOCKED &&
        !bag.IsTtiBlocked &&
        bag.ExpiredAt > nowUtc &&
        string.Equals(bag.BlockReasonCode, "TEMP_EXCURSION", StringComparison.OrdinalIgnoreCase);

    public static bool IsZoneCompatibleWithBag(StorageZone zone, BloodBag bag, DateTime nowUtc) =>
        IsZoneCompatibleWithStatus(zone, bag.Status) ||
        (zone == StorageZone.QUARANTINE && CanHoldLockedBagInQuarantine(bag, nowUtc));

    public static string StorageZoneHint(StorageZone zone) => zone switch
    {
        StorageZone.QUARANTINE => "Biệt trữ chờ xét nghiệm",
        StorageZone.RELEASED => "Sẵn sàng cấp phát (Kho an toàn)",
        StorageZone.DISPOSAL_HOLD => "Cách ly chờ hủy (Biohazard)",
        _ => string.Empty
    };

    private static bool HasConfiguredTempRange(BloodComponentType componentType) =>
        componentType.MinTemp <= componentType.MaxTemp &&
        (componentType.MinTemp != 0m || componentType.MaxTemp != 0m);
}
