using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Modules.Clinical.Processing;

public enum CompatibilityTier
{
    EXACT_MATCH = 0,
    MAJOR_COMPATIBLE = 1,
    MINOR_COMPATIBLE_WARNING = 2,
    EMERGENCY_RH_OVERRIDE = 3,
    INCOMPATIBLE = 99
}

public sealed record CompatibilityEvaluation(
    bool IsCompatible,
    CompatibilityTier Tier,
    int PriorityRank,
    bool RequiresAntiDProphylaxis,
    string? Warning);

public static class BloodCompatibilityRules
{
    public static readonly (BloodType BloodType, RhFactor RhFactor)[] StandardBloodGroups =
    {
        (BloodType.O, RhFactor.POSITIVE),
        (BloodType.O, RhFactor.NEGATIVE),
        (BloodType.A, RhFactor.POSITIVE),
        (BloodType.A, RhFactor.NEGATIVE),
        (BloodType.B, RhFactor.POSITIVE),
        (BloodType.B, RhFactor.NEGATIVE),
        (BloodType.AB, RhFactor.POSITIVE),
        (BloodType.AB, RhFactor.NEGATIVE)
    };

    public static string FormatBloodGroup(BloodType bloodType, RhFactor rhFactor)
    {
        var rhSymbol = rhFactor switch
        {
            RhFactor.POSITIVE => "+",
            RhFactor.NEGATIVE => "-",
            _ => throw new ArgumentOutOfRangeException(nameof(rhFactor), rhFactor, "Yếu tố Rh không hợp lệ.")
        };
        return $"{bloodType}{rhSymbol}";
    }

    public static string FormatBloodGroup(BloodType? bloodType, RhFactor? rhFactor)
    {
        if (!bloodType.HasValue || !rhFactor.HasValue)
        {
            return "Chưa rõ";
        }

        return FormatBloodGroup(bloodType.Value, rhFactor.Value);
    }

    /// <summary>
    /// Xác định nhóm máu đích cấp cứu toàn cầu khi bệnh nhân tối khẩn chưa rõ nhóm máu:
    /// - Hồng cầu / Máu toàn phần: ưu tiên O Rh(-) (nam hoặc nữ >= 50 tuổi có thể bật ngoại lệ cấp cứu sang O Rh+).
    /// - Huyết tương / Tiểu cầu: nhóm AB (không có kháng thể anti-A/anti-B).
    /// </summary>
    public static (BloodType BloodType, RhFactor RhFactor) ResolveUnknownEmergencyTargetGroup(BloodComponentType? componentType)
    {
        var ruleType = componentType?.CompatibilityRuleType
            ?? ResolveRuleType(componentType?.TypeCode ?? ComponentCode.WB);

        return ruleType switch
        {
            CompatibilityRuleType.PLASMA or CompatibilityRuleType.PLATELET => (BloodType.AB, RhFactor.POSITIVE),
            _ => (BloodType.O, RhFactor.NEGATIVE)
        };
    }

    /// <summary>
    /// Xác định bệnh nhân có thuộc nhóm nữ độ tuổi sinh đẻ (&lt; 50 tuổi) hoặc chưa rõ giới tính/tuổi hay không.
    /// Nhóm này bắt buộc ưu tiên hồng cầu O Rh(-) trong cấp cứu chưa rõ nhóm máu (không tự động mở O Rh+ nếu chưa có xác nhận ngoại lệ).
    /// </summary>
    public static bool IsChildbearingPotentialFemale(string? gender, DateOnly? dateOfBirth, DateOnly today)
    {
        if (string.IsNullOrWhiteSpace(gender))
        {
            return true;
        }

        if (string.Equals(gender.Trim(), "Nam", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.Equals(gender.Trim(), "Nữ", StringComparison.OrdinalIgnoreCase))
        {
            if (!dateOfBirth.HasValue)
            {
                return true;
            }

            var age = today.Year - dateOfBirth.Value.Year;
            if (dateOfBirth.Value > today.AddYears(-age))
            {
                age--;
            }

            return age < 50;
        }

        return true;
    }

    public static bool IsExactMatch(BloodType recipientBloodType, RhFactor recipientRh, BloodType donorBloodType, RhFactor donorRh)
    {
        return recipientBloodType == donorBloodType && recipientRh == donorRh;
    }

    public static CompatibilityRuleType ResolveRuleType(ComponentCode componentCode) => componentCode switch
    {
        ComponentCode.WB or ComponentCode.PRBC => CompatibilityRuleType.RBC,
        ComponentCode.FFP => CompatibilityRuleType.PLASMA,
        ComponentCode.PLT => CompatibilityRuleType.PLATELET,
        _ => CompatibilityRuleType.RBC
    };

    public static CompatibilityEvaluation EvaluateCompatibility(
        BloodComponentType? componentType,
        BloodType recipientBloodType,
        RhFactor recipientRh,
        BloodType donorBloodType,
        RhFactor donorRh,
        bool allowEmergencyRhOverride = false)
    {
        var ruleType = componentType?.CompatibilityRuleType
            ?? ResolveRuleType(componentType?.TypeCode ?? ComponentCode.WB);
        return EvaluateCompatibility(ruleType, recipientBloodType, recipientRh, donorBloodType, donorRh, allowEmergencyRhOverride);
    }

    public static CompatibilityEvaluation EvaluateCompatibility(
        CompatibilityRuleType ruleType,
        BloodType recipientBloodType,
        RhFactor recipientRh,
        BloodType donorBloodType,
        RhFactor donorRh,
        bool allowEmergencyRhOverride = false)
    {
        if (IsExactMatch(recipientBloodType, recipientRh, donorBloodType, donorRh))
        {
            return new CompatibilityEvaluation(true, CompatibilityTier.EXACT_MATCH, 0, false, null);
        }

        return ruleType switch
        {
            CompatibilityRuleType.RBC => EvaluateRbcCompatibility(recipientBloodType, recipientRh, donorBloodType, donorRh, allowEmergencyRhOverride),
            CompatibilityRuleType.PLASMA => EvaluatePlasmaCompatibility(recipientBloodType, donorBloodType),
            CompatibilityRuleType.PLATELET => EvaluatePlateletCompatibility(donorBloodType, donorRh, recipientBloodType, recipientRh),
            _ => new CompatibilityEvaluation(false, CompatibilityTier.INCOMPATIBLE, 99, false, null)
        };
    }

    public static bool IsCompatible(
        BloodComponentType? componentType,
        BloodType recipientBloodType,
        RhFactor recipientRh,
        BloodType donorBloodType,
        RhFactor donorRh,
        bool allowEmergencyRhOverride = false)
    {
        return EvaluateCompatibility(componentType, recipientBloodType, recipientRh, donorBloodType, donorRh, allowEmergencyRhOverride).IsCompatible;
    }

    public static bool IsCompatible(
        CompatibilityRuleType ruleType,
        BloodType recipientBloodType,
        RhFactor recipientRh,
        BloodType donorBloodType,
        RhFactor donorRh,
        bool allowEmergencyRhOverride = false)
    {
        return EvaluateCompatibility(ruleType, recipientBloodType, recipientRh, donorBloodType, donorRh, allowEmergencyRhOverride).IsCompatible;
    }

    public static bool IsCompatible(
        ComponentCode componentCode,
        BloodType recipientBloodType,
        RhFactor recipientRh,
        BloodType donorBloodType,
        RhFactor donorRh,
        bool allowEmergencyRhOverride = false)
    {
        return EvaluateCompatibility(ResolveRuleType(componentCode), recipientBloodType, recipientRh, donorBloodType, donorRh, allowEmergencyRhOverride).IsCompatible;
    }

    /// <summary>
    /// Đánh giá tương thích tiểu cầu (PLT) theo bậc ưu tiên:
    /// ExactMatch > MajorCompatible (cùng ABO hoặc tương thích huyết tương) > MinorCompatibleWithWarning (AB nhận A/B/O).
    /// Cho phép bệnh nhân Rh(-) nhận PLT Rh(+) kèm cảnh báo dự phòng Anti-D.
    /// </summary>
    public static CompatibilityEvaluation EvaluatePlateletCompatibility(
        BloodType donorAbo,
        RhFactor donorRh,
        BloodType patientAbo,
        RhFactor patientRh)
    {
        var requiresAntiD = patientRh == RhFactor.NEGATIVE && donorRh == RhFactor.POSITIVE;
        var antiDNote = requiresAntiD
            ? "Cần cân nhắc dự phòng globulin miễn dịch Anti-D (bệnh nhân Rh(-) nhận tiểu cầu Rh(+))."
            : null;

        if (patientAbo == donorAbo && patientRh == donorRh)
        {
            return new CompatibilityEvaluation(true, CompatibilityTier.EXACT_MATCH, 0, false, null);
        }

        // Bậc 1: Cùng nhóm ABO (khác Rh) hoặc tương thích huyết tương chuẩn (Major compatible).
        if (patientAbo == donorAbo || IsPlasmaAboCompatible(patientAbo, donorAbo))
        {
            var warning = requiresAntiD
                ? antiDNote
                : null;
            return new CompatibilityEvaluation(true, CompatibilityTier.MAJOR_COMPATIBLE, 1, requiresAntiD, warning);
        }

        // Bậc 2: Tương thích thứ yếu (Minor compatible với cảnh báo) - bệnh nhân AB có thể nhận tiểu cầu A/B/O.
        if (patientAbo == BloodType.AB)
        {
            var minorNote = $"Tương thích tiểu cầu thứ yếu: người bệnh AB nhận PLT nhóm {donorAbo} (theo dõi phản ứng tán huyết nhẹ do kháng thể huyết tương).";
            var warning = requiresAntiD ? $"{minorNote} {antiDNote}" : minorNote;
            return new CompatibilityEvaluation(true, CompatibilityTier.MINOR_COMPATIBLE_WARNING, 2, requiresAntiD, warning);
        }

        return new CompatibilityEvaluation(false, CompatibilityTier.INCOMPATIBLE, 99, false, null);
    }

    public static List<(BloodType BloodType, RhFactor RhFactor)> GetCompatibleDonorGroups(
        BloodComponentType? componentType,
        BloodType recipientBloodType,
        RhFactor recipientRh,
        bool includeCompatible,
        bool allowEmergencyRhOverride = false)
    {
        if (!includeCompatible && !allowEmergencyRhOverride)
        {
            return new List<(BloodType, RhFactor)> { (recipientBloodType, recipientRh) };
        }

        return StandardBloodGroups
            .Where(g =>
            {
                if (!includeCompatible && allowEmergencyRhOverride)
                {
                    return IsExactMatch(recipientBloodType, recipientRh, g.BloodType, g.RhFactor) ||
                           (g.BloodType == recipientBloodType && recipientRh == RhFactor.NEGATIVE && g.RhFactor == RhFactor.POSITIVE &&
                            EvaluateCompatibility(componentType, recipientBloodType, recipientRh, g.BloodType, g.RhFactor, true).IsCompatible);
                }
                return IsCompatible(componentType, recipientBloodType, recipientRh, g.BloodType, g.RhFactor, allowEmergencyRhOverride);
            })
            .ToList();
    }

    public static int GetUrgencyRank(UrgencyLevel urgencyLevel) => urgencyLevel switch
    {
        UrgencyLevel.EMERGENCY => 0,
        UrgencyLevel.URGENT => 1,
        UrgencyLevel.ROUTINE => 2,
        _ => 3
    };

    private static CompatibilityEvaluation EvaluateRbcCompatibility(
        BloodType recipientBloodType,
        RhFactor recipientRh,
        BloodType donorBloodType,
        RhFactor donorRh,
        bool allowEmergencyRhOverride)
    {
        if (!IsRbcAboCompatible(recipientBloodType, donorBloodType))
        {
            return new CompatibilityEvaluation(false, CompatibilityTier.INCOMPATIBLE, 99, false, null);
        }

        if (IsRhCompatible(recipientRh, donorRh))
        {
            return new CompatibilityEvaluation(true, CompatibilityTier.MAJOR_COMPATIBLE, 1, false, null);
        }

        if (allowEmergencyRhOverride && recipientRh == RhFactor.NEGATIVE && donorRh == RhFactor.POSITIVE)
        {
            return new CompatibilityEvaluation(
                true,
                CompatibilityTier.EMERGENCY_RH_OVERRIDE,
                3,
                true,
                "Ngoại lệ cấp cứu Rh(D): truyền hồng cầu Rh(+) cho bệnh nhân Rh(-) (chỉ áp dụng nam hoặc nữ > 50 tuổi, bắt buộc có xác nhận bác sĩ).");
        }

        return new CompatibilityEvaluation(false, CompatibilityTier.INCOMPATIBLE, 99, false, null);
    }

    private static CompatibilityEvaluation EvaluatePlasmaCompatibility(BloodType recipientBloodType, BloodType donorBloodType)
    {
        return IsPlasmaAboCompatible(recipientBloodType, donorBloodType)
            ? new CompatibilityEvaluation(true, CompatibilityTier.MAJOR_COMPATIBLE, 1, false, null)
            : new CompatibilityEvaluation(false, CompatibilityTier.INCOMPATIBLE, 99, false, null);
    }

    private static bool IsRbcAboCompatible(BloodType recipientBloodType, BloodType donorBloodType)
    {
        return recipientBloodType switch
        {
            BloodType.O => donorBloodType == BloodType.O,
            BloodType.A => donorBloodType is BloodType.A or BloodType.O,
            BloodType.B => donorBloodType is BloodType.B or BloodType.O,
            BloodType.AB => true,
            _ => false
        };
    }

    private static bool IsPlasmaAboCompatible(BloodType recipientBloodType, BloodType donorBloodType)
    {
        return recipientBloodType switch
        {
            BloodType.O => true,
            BloodType.A => donorBloodType is BloodType.A or BloodType.AB,
            BloodType.B => donorBloodType is BloodType.B or BloodType.AB,
            BloodType.AB => donorBloodType == BloodType.AB,
            _ => false
        };
    }

    private static bool IsRhCompatible(RhFactor recipientRh, RhFactor donorRh)
    {
        return recipientRh == RhFactor.POSITIVE || donorRh == RhFactor.NEGATIVE;
    }
}
