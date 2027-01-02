using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Clinical.BackgroundServices;
using HuyetMach175.Modules.Clinical.DTOs.BloodCoordination;
using HuyetMach175.Modules.Clinical.DTOs.BloodRequests;
using HuyetMach175.Modules.Clinical.Processing;
using HuyetMach175.SharedKernel.Common;

namespace HuyetMach175.Modules.Clinical.Mappings;

public static class BloodRequestMappings
{
    public static int ResolveCurrentStep(RequestStatus status) => status switch
    {
        RequestStatus.DRAFT => 0,
        RequestStatus.PENDING => 1,
        RequestStatus.READY => 3,
        RequestStatus.COMPLETED => 4,
        RequestStatus.REJECTED => -1,
        _ => 0
    };

    public static string FormatIssuanceModeText(IssuanceMode mode) => mode switch
    {
        IssuanceMode.FULL_CROSSMATCH => "Hòa hợp đầy đủ (3 môi trường)",
        IssuanceMode.URGENT_PENDING_AHG => "Khẩn cấp (chờ kết quả 37°C / AHG)",
        IssuanceMode.EMERGENCY_BYPASS => "Tối khẩn (cấp ngay - chưa hòa hợp)",
        _ => mode.ToString()
    };

    public static ClinicalBloodRequestDto ToClinicalDto(this BloodRequest request)
    {
        return new ClinicalBloodRequestDto
        {
            RequestId = request.RequestId,
            RequestCode = request.RequestCode,
            DepartmentName = request.Doctor?.Department?.DepartmentName,
            PatientId = request.PatientId,
            PatientCode = request.PatientCode,
            PatientName = request.PatientName,
            PatientGender = request.PatientGender,
            PatientDateOfBirth = request.PatientDateOfBirth,
            PatientBloodType = request.PatientBloodType,
            PatientRh = request.PatientRh,
            HasRecentTransfusionOrPregnancy = request.HasRecentTransfusionOrPregnancy,
            IssuanceMode = request.IssuanceMode,
            IssuanceModeText = FormatIssuanceModeText(request.IssuanceMode),
            PhysicianEmergencyApproval = request.PhysicianEmergencyApproval,
            TotalRequestedUnits = request.Items.Sum(i => i.RequestedUnits),
            TotalAllocatedUnits = request.Items.Sum(i => i.AllocatedUnits),
            TotalRequestedVolumeMl = request.Items.Sum(i => i.RequestedVolumeMl),
            TotalAllocatedVolumeMl = request.Items.Sum(i => i.AllocatedVolumeMl),
            UrgencyLevel = request.UrgencyLevel,
            Status = request.Status,
            CurrentStep = ResolveCurrentStep(request.Status),
            Diagnosis = request.Diagnosis,
            CreatedAt = request.CreatedAt
        };
    }

    public static CoordinationQueueItemDto ToQueueItemDto(this BloodRequest request)
    {
        return new CoordinationQueueItemDto
        {
            RequestId = request.RequestId,
            RequestCode = request.RequestCode,
            DepartmentName = request.Doctor?.Department?.DepartmentName,
            DoctorName = request.Doctor?.FullName,
            PatientId = request.PatientId,
            PatientCode = request.PatientCode,
            PatientName = request.PatientName,
            PatientGender = request.PatientGender,
            PatientDateOfBirth = request.PatientDateOfBirth,
            PatientBloodType = request.PatientBloodType,
            PatientRh = request.PatientRh,
            HasRecentTransfusionOrPregnancy = request.HasRecentTransfusionOrPregnancy,
            IssuanceMode = request.IssuanceMode,
            IssuanceModeText = FormatIssuanceModeText(request.IssuanceMode),
            PhysicianEmergencyApproval = request.PhysicianEmergencyApproval,
            UrgencyLevel = request.UrgencyLevel,
            Status = request.Status,
            TotalRequestedUnits = request.Items.Sum(i => i.RequestedUnits),
            TotalAllocatedUnits = request.Items.Sum(i => i.AllocatedUnits),
            TotalRequestedVolumeMl = request.Items.Sum(i => i.RequestedVolumeMl),
            TotalAllocatedVolumeMl = request.Items.Sum(i => i.AllocatedVolumeMl),
            CreatedAt = request.CreatedAt,
            Items = request.Items
                .OrderBy(i => i.RequestItemId)
                .Select(i => i.ToItemDetailDto())
                .ToList()
        };
    }

    public static BloodRequestItemDetailDto ToItemDetailDto(this BloodRequestItem item)
    {
        var isFulfilled = BloodVolumeAllocationPolicy.IsItemFulfilled(item, item.ComponentType?.TypeCode);
        return new BloodRequestItemDetailDto
        {
            RequestItemId = item.RequestItemId,
            ComponentTypeId = item.ComponentTypeId,
            ComponentCode = item.ComponentType?.TypeCode ?? ComponentCode.WB,
            ComponentName = item.ComponentType?.TypeName ?? string.Empty,
            RequestedUnits = item.RequestedUnits,
            AllocatedUnits = item.AllocatedUnits,
            RequestedVolumeMl = item.RequestedVolumeMl,
            AllocatedVolumeMl = item.AllocatedVolumeMl,
            RemainingVolumeMl = isFulfilled ? 0 : Math.Max(0, item.RequestedVolumeMl - item.AllocatedVolumeMl),
            IsFulfilledWithinTolerance = item.IsFulfilledWithinTolerance,
            IsFulfilled = isFulfilled
        };
    }

    public static AvailableBloodBagDto ToAvailableBagDto(
        this BloodBag bag,
        BloodType recipientBloodType,
        RhFactor recipientRh,
        BloodComponentType? componentType,
        bool allowEmergencyRhOverride = false)
    {
        var eval = BloodCompatibilityRules.EvaluateCompatibility(
            componentType,
            recipientBloodType,
            recipientRh,
            bag.BloodType,
            bag.RhFactor,
            allowEmergencyRhOverride);
        return new AvailableBloodBagDto
        {
            BagId = bag.BagId,
            Barcode = bag.Barcode,
            VolumeMl = bag.VolumeMl,
            ExpiresAt = bag.ExpiredAt,
            LocationName = bag.Location != null
                ? $"{bag.Location.RefrigeratorName} - {bag.Location.ShelfNumber}"
                : null,
            BloodType = BloodCompatibilityRules.FormatBloodGroup(bag.BloodType, bag.RhFactor),
            BloodTypeCode = bag.BloodType,
            RhFactor = bag.RhFactor,
            IsExactMatch = eval.Tier == CompatibilityTier.EXACT_MATCH,
            IsCompatible = eval.IsCompatible,
            CompatibilityTier = eval.Tier.ToString(),
            RequiresAntiDProphylaxis = eval.RequiresAntiDProphylaxis,
            CompatibilityWarning = eval.Warning
        };
    }

    public static AllocatedBagSummaryDto ToAllocatedBagSummaryDto(this BloodBag bag, BloodType? recipientBloodType, RhFactor? recipientRh)
    {
        return new AllocatedBagSummaryDto
        {
            BagId = bag.BagId,
            Barcode = bag.Barcode,
            BloodType = BloodCompatibilityRules.FormatBloodGroup(bag.BloodType, bag.RhFactor),
            VolumeMl = bag.VolumeMl,
            ExpiresAt = bag.ExpiredAt,
            IsExactMatch = recipientBloodType.HasValue
                && recipientRh.HasValue
                && BloodCompatibilityRules.IsExactMatch(recipientBloodType.Value, recipientRh.Value, bag.BloodType, bag.RhFactor)
        };
    }

    public static BloodRequestDetailDto ToDetailDto(this BloodRequest request)
    {
        return new BloodRequestDetailDto
        {
            RequestId = request.RequestId,
            RequestCode = request.RequestCode,
            DoctorId = request.DoctorId,
            DoctorName = request.Doctor?.FullName,
            DepartmentId = request.Doctor?.DepartmentId,
            DepartmentName = request.Doctor?.Department?.DepartmentName,
            PatientId = request.PatientId,
            PatientCode = request.PatientCode,
            PatientName = request.PatientName,
            PatientGender = request.PatientGender,
            PatientDateOfBirth = request.PatientDateOfBirth,
            PatientBloodType = request.PatientBloodType,
            PatientRh = request.PatientRh,
            HasRecentTransfusionOrPregnancy = request.HasRecentTransfusionOrPregnancy,
            IssuanceMode = request.IssuanceMode,
            IssuanceModeText = FormatIssuanceModeText(request.IssuanceMode),
            PhysicianEmergencyApproval = request.PhysicianEmergencyApproval,
            UrgencyLevel = request.UrgencyLevel,
            Diagnosis = request.Diagnosis,
            Status = request.Status,
            CurrentStep = ResolveCurrentStep(request.Status),
            RejectionReason = request.RejectionReason,
            TotalRequestedUnits = request.Items.Sum(i => i.RequestedUnits),
            TotalAllocatedUnits = request.Items.Sum(i => i.AllocatedUnits),
            TotalRequestedVolumeMl = request.Items.Sum(i => i.RequestedVolumeMl),
            TotalAllocatedVolumeMl = request.Items.Sum(i => i.AllocatedVolumeMl),
            CreatedAt = request.CreatedAt,
            Items = request.Items
                .OrderBy(i => i.RequestItemId)
                .Select(i => i.ToItemDetailDto())
                .ToList(),
            Allocations = request.Allocations
                .OrderBy(a => a.AllocationId)
                .Select(a => new BloodRequestAllocationDto
                {
                    AllocationId = a.AllocationId,
                    BagId = a.BagId,
                    Barcode = a.Bag?.Barcode ?? string.Empty,
                    ComponentTypeId = a.Bag?.ComponentTypeId ?? Guid.Empty,
                    ComponentCode = a.Bag?.ComponentType?.TypeCode,
                    ComponentName = a.Bag?.ComponentType?.TypeName ?? string.Empty,
                    BloodType = a.Bag?.BloodType,
                    RhFactor = a.Bag?.RhFactor,
                    VolumeMl = a.Bag?.VolumeMl ?? 0,
                    ExpiredAt = a.Bag?.ExpiredAt,
                    BagStatus = a.Bag?.Status,
                    Status = a.Status,
                    ReservedAt = a.ReservedAt,
                    ReservationExpiresAt = a.Status == AllocationStatus.RESERVED
                        ? ReservationExpirationWorker.GetEffectiveExpiresAt(a)
                        : a.ReservationExpiresAt,
                    ReservedByName = a.ReservedByUser?.FullName,
                    IssuedAt = a.IssuedAt,
                    IssuedByName = a.IssuedByUser?.FullName,
                    ReceivedByName = a.ReceivedByUser?.FullName,
                    CrossmatchStatus = a.Crossmatch?.OverallResult,
                    CrossmatchStatusText = a.Crossmatch != null
                        ? Services.CrossmatchService.FormatCrossmatchOverallText(a.Crossmatch.OverallResult)
                        : null
                })
                .ToList()
        };
    }
}
