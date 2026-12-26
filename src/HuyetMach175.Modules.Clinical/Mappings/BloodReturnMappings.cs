using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Clinical.DTOs.BloodReturns;
using HuyetMach175.Modules.Clinical.Processing;
using HuyetMach175.SharedKernel.Common;

namespace HuyetMach175.Modules.Clinical.Mappings;

public static class BloodReturnMappings
{
    public static CreateBloodReturnResponse ToCreateResponse(
        this BloodReturn bloodReturn,
        BloodAllocation allocation,
        User returnedByUser,
        bool isEligibleForRestockEvaluation,
        List<string> warningFlags)
    {
        var bag = allocation.Bag!;
        var request = allocation.Request!;

        return new CreateBloodReturnResponse
        {
            ReturnId = bloodReturn.ReturnId,
            ReturnCode = bloodReturn.ReturnCode,
            BloodReturnBatchId = bloodReturn.BloodReturnBatchId,
            BatchCode = bloodReturn.BloodReturnBatch?.BatchCode,
            BatchStatus = bloodReturn.BloodReturnBatch?.Status,
            AllocationId = allocation.AllocationId,
            RequestId = request.RequestId,
            RequestCode = request.RequestCode,
            PatientCode = request.PatientCode,
            PatientName = request.PatientName,
            BagId = bag.BagId,
            Barcode = bag.Barcode,
            ComponentName = bag.ComponentType?.TypeName ?? string.Empty,
            BloodType = BloodCompatibilityRules.FormatBloodGroup(bag.BloodType, bag.RhFactor),
            VolumeMl = bag.VolumeMl,
            ReturnReason = bloodReturn.ReturnReason,
            Qualified = bloodReturn.Qualified,
            FinalAction = bloodReturn.FinalAction,
            BagStatus = bag.Status,
            ReturnedById = returnedByUser.UserId,
            ReturnedByName = returnedByUser.FullName,
            ProcessedAt = bloodReturn.ProcessedAt,
            IsEligibleForRestockEvaluation = isEligibleForRestockEvaluation,
            WarningFlags = warningFlags
        };
    }

    public static CancelBloodReturnResponse ToCancelResponse(
        this BloodReturn bloodReturn,
        BloodBag bag,
        User cancelledByUser,
        string? cancelReason)
    {
        return new CancelBloodReturnResponse
        {
            ReturnId = bloodReturn.ReturnId,
            ReturnCode = bloodReturn.ReturnCode,
            AllocationId = bloodReturn.AllocationId,
            BagId = bag.BagId,
            Barcode = bag.Barcode,
            FinalAction = bloodReturn.FinalAction,
            BagStatus = bag.Status,
            CancelReason = cancelReason,
            CancelledById = cancelledByUser.UserId,
            CancelledByName = cancelledByUser.FullName,
            CancelledAt = bloodReturn.ProcessedAt
        };
    }

    public static PendingBloodReturnDto ToPendingDto(
        this BloodReturn bloodReturn,
        int previousRestockCount,
        List<string> clinicalChecklistWarnings,
        DateTime nowUtc)
    {
        var allocation = bloodReturn.Allocation!;
        var bag = allocation.Bag!;
        var request = allocation.Request!;
        var componentType = bag.ComponentType;
        var receivedAt = BloodReturnProcessing.ResolveBbnkReceivedAt(bloodReturn, nowUtc);
        var mandatoryReasons = BloodReturnProcessing.EvaluateRestockEligibility(
            bag,
            previousRestockCount,
            nowUtc,
            allocation.IssuedAt,
            receivedAt);

        return new PendingBloodReturnDto
        {
            ReturnId = bloodReturn.ReturnId,
            ReturnCode = bloodReturn.ReturnCode,
            BloodReturnBatchId = bloodReturn.BloodReturnBatchId,
            BatchCode = bloodReturn.BloodReturnBatch?.BatchCode,
            BatchStatus = bloodReturn.BloodReturnBatch?.Status,
            AllocationId = bloodReturn.AllocationId,
            BagId = bag.BagId,
            Barcode = bag.Barcode,
            ComponentCode = componentType?.TypeCode ?? ComponentCode.WB,
            ComponentName = componentType?.TypeName ?? string.Empty,
            BloodType = BloodCompatibilityRules.FormatBloodGroup(bag.BloodType, bag.RhFactor),
            VolumeMl = bag.VolumeMl,
            ExpiredAt = bag.ExpiredAt,
            IsExpired = bag.ExpiredAt <= nowUtc,
            RequestId = request.RequestId,
            RequestCode = request.RequestCode,
            PatientCode = request.PatientCode,
            PatientName = request.PatientName,
            DepartmentName = request.Doctor?.Department?.DepartmentName,
            ReturnedById = bloodReturn.ReturnedBy,
            ReturnedByName = bloodReturn.ReturnedByUser?.FullName,
            ReturnReason = bloodReturn.ReturnReason,
            FinalAction = bloodReturn.FinalAction,
            BagStatus = bag.Status,
            ProcessedAt = bloodReturn.ProcessedAt,
            AllowRestock = componentType?.AllowRestock ?? true,
            PreviousRestockCount = previousRestockCount,
            MaxRestockCount = componentType?.MaxRestockCount ?? 1,
            MaxOutsideMinutesForRestock = componentType?.MaxOutsideMinutesForRestock,
            MinTemp = componentType?.MinTemp ?? 0m,
            MaxTemp = componentType?.MaxTemp ?? 0m,
            StorageTemperatureLabel = BloodComponentStorageRules.StorageHint(componentType),
            RequiresMandatoryDiscard = mandatoryReasons.Count > 0,
            MandatoryDiscardReasons = mandatoryReasons,
            ClinicalChecklistWarnings = clinicalChecklistWarnings
        };
    }

    public static ReturnInspectionDto ToInspectionDto(
        this BloodReturn bloodReturn,
        Guid? previousLocationId,
        string? previousLocationName,
        int previousRestockCount,
        List<string> clinicalChecklistWarnings,
        DateTime nowUtc)
    {
        var allocation = bloodReturn.Allocation!;
        var bag = allocation.Bag!;
        var request = allocation.Request!;
        var componentType = bag.ComponentType;
        var receivedAt = BloodReturnProcessing.ResolveBbnkReceivedAt(bloodReturn, nowUtc);
        var mandatoryReasons = BloodReturnProcessing.EvaluateRestockEligibility(
            bag,
            previousRestockCount,
            nowUtc,
            allocation.IssuedAt,
            receivedAt);
        var minutesSinceIssued = BloodReturnProcessing.CalculateOutsideMinutes(allocation.IssuedAt, receivedAt);

        return new ReturnInspectionDto
        {
            ReturnId = bloodReturn.ReturnId,
            ReturnCode = bloodReturn.ReturnCode,
            BloodReturnBatchId = bloodReturn.BloodReturnBatchId,
            BatchCode = bloodReturn.BloodReturnBatch?.BatchCode,
            BatchStatus = bloodReturn.BloodReturnBatch?.Status,
            AllocationId = bloodReturn.AllocationId,
            BagId = bag.BagId,
            Barcode = bag.Barcode,
            ComponentTypeId = bag.ComponentTypeId,
            ComponentCode = componentType?.TypeCode ?? ComponentCode.WB,
            ComponentName = componentType?.TypeName ?? string.Empty,
            BloodType = BloodCompatibilityRules.FormatBloodGroup(bag.BloodType, bag.RhFactor),
            VolumeMl = bag.VolumeMl,
            CollectedAt = bag.CollectedAt,
            ExpiredAt = bag.ExpiredAt,
            IsExpired = bag.ExpiredAt <= nowUtc,
            BagStatus = bag.Status,
            PreviousLocationId = previousLocationId,
            PreviousLocationName = previousLocationName,
            RequestId = request.RequestId,
            RequestCode = request.RequestCode,
            PatientCode = request.PatientCode,
            PatientName = request.PatientName,
            DepartmentName = request.Doctor?.Department?.DepartmentName,
            DoctorName = request.Doctor?.FullName,
            ReturnedById = bloodReturn.ReturnedBy,
            ReturnedByName = bloodReturn.ReturnedByUser?.FullName,
            ReturnReason = bloodReturn.ReturnReason,
            Qualified = bloodReturn.Qualified,
            FinalAction = bloodReturn.FinalAction,
            ReturnedAt = bloodReturn.ProcessedAt,
            AllowRestock = componentType?.AllowRestock ?? true,
            PreviousRestockCount = previousRestockCount,
            MaxRestockCount = componentType?.MaxRestockCount ?? 1,
            MaxOutsideMinutesForRestock = componentType?.MaxOutsideMinutesForRestock,
            MinutesSinceIssued = minutesSinceIssued,
            MinTemp = componentType?.MinTemp ?? 0m,
            MaxTemp = componentType?.MaxTemp ?? 0m,
            StorageTemperatureLabel = BloodComponentStorageRules.StorageHint(componentType),
            RequiresMandatoryDiscard = mandatoryReasons.Count > 0,
            MandatoryDiscardReasons = mandatoryReasons,
            ClinicalChecklistWarnings = clinicalChecklistWarnings
        };
    }

    public static ProcessBloodReturnResponse ToProcessResponse(
        this BloodReturn bloodReturn,
        BloodBag bag,
        StorageLocation? targetLocation,
        string? appliedDiscardReason,
        User inspectedByUser,
        string message)
    {
        return new ProcessBloodReturnResponse
        {
            ReturnId = bloodReturn.ReturnId,
            ReturnCode = bloodReturn.ReturnCode,
            BloodReturnBatchId = bloodReturn.BloodReturnBatchId,
            BatchCode = bloodReturn.BloodReturnBatch?.BatchCode,
            BatchStatus = bloodReturn.BloodReturnBatch?.Status,
            AllocationId = bloodReturn.AllocationId,
            BagId = bag.BagId,
            Barcode = bag.Barcode,
            ComponentName = bag.ComponentType?.TypeName ?? string.Empty,
            BloodType = BloodCompatibilityRules.FormatBloodGroup(bag.BloodType, bag.RhFactor),
            VolumeMl = bag.VolumeMl,
            Qualified = bloodReturn.Qualified,
            FinalAction = bloodReturn.FinalAction,
            BagStatus = bag.Status,
            AllocationStatus = bloodReturn.Allocation!.Status,
            NewLocationId = targetLocation?.LocationId,
            NewLocationName = targetLocation != null ? $"{targetLocation.RefrigeratorName} - {targetLocation.ShelfNumber}" : null,
            DiscardReason = appliedDiscardReason,
            InspectedById = inspectedByUser.UserId,
            InspectedByName = inspectedByUser.FullName,
            ProcessedAt = bloodReturn.ProcessedAt,
            Message = message
        };
    }

    public static ReturnBatchDto ToReturnBatchDto(
        this BloodReturnBatch batch,
        Dictionary<Guid, int> restockCounts,
        Dictionary<Guid, List<string>> clinicalWarningsMap,
        DateTime nowUtc)
    {
        var items = batch.Returns
            .OrderBy(r => r.ProcessedAt)
            .ThenBy(r => r.ReturnId)
            .Select(r =>
            {
                var allocation = r.Allocation!;
                var bag = allocation.Bag!;
                var request = allocation.Request!;
                var componentType = bag.ComponentType;
                var prevRestockCount = restockCounts.GetValueOrDefault(bag.BagId, 0);
                var mandatoryReasons = BloodReturnProcessing.EvaluateRestockEligibility(bag, prevRestockCount, nowUtc);
                var warnings = clinicalWarningsMap.GetValueOrDefault(r.ReturnId) ?? new List<string>();

                return new ReturnBatchItemDto
                {
                    ReturnId = r.ReturnId,
                    ReturnCode = r.ReturnCode,
                    AllocationId = r.AllocationId,
                    BagId = bag.BagId,
                    Barcode = bag.Barcode,
                    ComponentCode = componentType?.TypeCode ?? ComponentCode.WB,
                    ComponentName = componentType?.TypeName ?? string.Empty,
                    BloodType = BloodCompatibilityRules.FormatBloodGroup(bag.BloodType, bag.RhFactor),
                    VolumeMl = bag.VolumeMl,
                    ExpiredAt = bag.ExpiredAt,
                    IsExpired = bag.ExpiredAt <= nowUtc,
                    RequestId = request.RequestId,
                    RequestCode = request.RequestCode,
                    PatientCode = request.PatientCode,
                    PatientName = request.PatientName,
                    ReturnReason = r.ReturnReason,
                    Qualified = r.Qualified,
                    FinalAction = r.FinalAction,
                    BagStatus = bag.Status,
                    ProcessedAt = r.ProcessedAt,
                    AllowRestock = componentType?.AllowRestock ?? true,
                    PreviousRestockCount = prevRestockCount,
                    MaxRestockCount = componentType?.MaxRestockCount ?? 1,
                    MaxOutsideMinutesForRestock = componentType?.MaxOutsideMinutesForRestock,
                    MinTemp = componentType?.MinTemp ?? 0m,
                    MaxTemp = componentType?.MaxTemp ?? 0m,
                    StorageTemperatureLabel = BloodComponentStorageRules.StorageHint(componentType),
                    RequiresMandatoryDiscard = mandatoryReasons.Count > 0,
                    MandatoryDiscardReasons = mandatoryReasons,
                    ClinicalChecklistWarnings = warnings
                };
            })
            .ToList();

        return new ReturnBatchDto
        {
            BatchId = batch.Id,
            BatchCode = batch.BatchCode,
            Status = batch.Status,
            DepartmentId = batch.DepartmentId,
            DepartmentName = batch.Department?.DepartmentName ?? string.Empty,
            CreatedByUserId = batch.CreatedByUserId,
            CreatedByName = batch.CreatedByUser?.FullName,
            CreatedAt = batch.CreatedAt,
            DispatchedByUserId = batch.DispatchedByUserId,
            DispatchedByName = batch.DispatchedByUser?.FullName,
            DispatchedAt = batch.DispatchedAt,
            ReceivedByUserId = batch.ReceivedByUserId,
            ReceivedByName = batch.ReceivedByUser?.FullName,
            ReceivedAt = batch.ReceivedAt,
            CompletedAt = batch.CompletedAt,
            Notes = batch.Notes,
            TotalItems = items.Count,
            TotalVolumeMl = items.Sum(i => i.VolumeMl),
            PendingInspectionCount = items.Count(i => i.FinalAction == ReturnFinalAction.PENDING_INSPECTION),
            RestockedCount = items.Count(i => i.FinalAction == ReturnFinalAction.RESTOCK),
            DiscardedCount = items.Count(i => i.FinalAction == ReturnFinalAction.DISCARD),
            CancelledCount = items.Count(i => i.FinalAction == ReturnFinalAction.CANCELLED),
            Items = items
        };
    }
}
