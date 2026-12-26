using System.ComponentModel.DataAnnotations;
using HuyetMach175.Api.Data.Enums;
using Microsoft.AspNetCore.Mvc;

namespace HuyetMach175.Modules.Clinical.DTOs.BloodReturns;

public class BloodReturnChecklistDto
{
    public bool IsUnusedFullVolume { get; set; }
    public bool IsBagIntact { get; set; }
    public bool IsLabelClear { get; set; }
    public bool IsStoredUnder30Mins { get; set; }
}

public class CreateBloodReturnRequest
{
    [Required(ErrorMessage = "Mã phân bổ (allocationId) là bắt buộc.")]
    public Guid AllocationId { get; set; }

    [Required(ErrorMessage = "Lý do hoàn trả (returnReason) là bắt buộc.")]
    [MaxLength(255, ErrorMessage = "Lý do hoàn trả tối đa 255 ký tự.")]
    public string ReturnReason { get; set; } = string.Empty;

    [Required(ErrorMessage = "Bảng kiểm điều kiện hoàn trả (checklist) là bắt buộc.")]
    public BloodReturnChecklistDto Checklist { get; set; } = new BloodReturnChecklistDto();
}

public class CreateBloodReturnResponse
{
    public Guid ReturnId { get; set; }
    public string ReturnCode { get; set; } = string.Empty;
    public Guid? BloodReturnBatchId { get; set; }
    public string? BatchCode { get; set; }
    public ReturnBatchStatus? BatchStatus { get; set; }
    public Guid AllocationId { get; set; }
    public Guid RequestId { get; set; }
    public string RequestCode { get; set; } = string.Empty;
    public string PatientCode { get; set; } = string.Empty;
    public string PatientName { get; set; } = string.Empty;
    public Guid BagId { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public string ComponentName { get; set; } = string.Empty;
    public string BloodType { get; set; } = string.Empty;
    public int VolumeMl { get; set; }
    public string ReturnReason { get; set; } = string.Empty;
    public bool Qualified { get; set; }
    public ReturnFinalAction FinalAction { get; set; }
    public BagStatus BagStatus { get; set; }
    public Guid ReturnedById { get; set; }
    public string? ReturnedByName { get; set; }
    public DateTime ProcessedAt { get; set; }
    public bool IsEligibleForRestockEvaluation { get; set; }
    public List<string> WarningFlags { get; set; } = new List<string>();
}

public class CancelBloodReturnRequest
{
    [MaxLength(255, ErrorMessage = "Lý do hủy phiếu hoàn trả tối đa 255 ký tự.")]
    public string? CancelReason { get; set; }
}

public class CancelBloodReturnResponse
{
    public Guid ReturnId { get; set; }
    public string ReturnCode { get; set; } = string.Empty;
    public Guid AllocationId { get; set; }
    public Guid BagId { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public ReturnFinalAction FinalAction { get; set; }
    public BagStatus BagStatus { get; set; }
    public string? CancelReason { get; set; }
    public Guid CancelledById { get; set; }
    public string? CancelledByName { get; set; }
    public DateTime CancelledAt { get; set; }
}

public class PendingBloodReturnFilterDto
{
    [FromQuery(Name = "search")]
    public string? Search { get; set; }

    [FromQuery(Name = "pageNumber")]
    public int PageNumber { get; set; } = 1;

    [FromQuery(Name = "pageSize")]
    public int PageSize { get; set; } = 20;
}

public class PendingBloodReturnDto
{
    public Guid ReturnId { get; set; }
    public string ReturnCode { get; set; } = string.Empty;
    public Guid? BloodReturnBatchId { get; set; }
    public string? BatchCode { get; set; }
    public ReturnBatchStatus? BatchStatus { get; set; }
    public Guid AllocationId { get; set; }
    public Guid BagId { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public ComponentCode ComponentCode { get; set; }
    public string ComponentName { get; set; } = string.Empty;
    public string BloodType { get; set; } = string.Empty;
    public int VolumeMl { get; set; }
    public DateTime ExpiredAt { get; set; }
    public bool IsExpired { get; set; }
    public Guid RequestId { get; set; }
    public string RequestCode { get; set; } = string.Empty;
    public string PatientCode { get; set; } = string.Empty;
    public string PatientName { get; set; } = string.Empty;
    public string? DepartmentName { get; set; }
    public Guid ReturnedById { get; set; }
    public string? ReturnedByName { get; set; }
    public string ReturnReason { get; set; } = string.Empty;
    public ReturnFinalAction FinalAction { get; set; }
    public BagStatus BagStatus { get; set; }
    public DateTime ProcessedAt { get; set; }
    public bool AllowRestock { get; set; }
    public int PreviousRestockCount { get; set; }
    public int MaxRestockCount { get; set; }
    public int? MaxOutsideMinutesForRestock { get; set; }
    public decimal MinTemp { get; set; }
    public decimal MaxTemp { get; set; }
    public string StorageTemperatureLabel { get; set; } = string.Empty;
    public bool RequiresMandatoryDiscard { get; set; }
    public List<string> MandatoryDiscardReasons { get; set; } = new List<string>();
    public List<string> ClinicalChecklistWarnings { get; set; } = new List<string>();
}

public class ReturnInspectionDto
{
    public Guid ReturnId { get; set; }
    public string ReturnCode { get; set; } = string.Empty;
    public Guid? BloodReturnBatchId { get; set; }
    public string? BatchCode { get; set; }
    public ReturnBatchStatus? BatchStatus { get; set; }
    public Guid AllocationId { get; set; }
    public Guid BagId { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public Guid ComponentTypeId { get; set; }
    public ComponentCode ComponentCode { get; set; }
    public string ComponentName { get; set; } = string.Empty;
    public string BloodType { get; set; } = string.Empty;
    public int VolumeMl { get; set; }
    public DateTime CollectedAt { get; set; }
    public DateTime ExpiredAt { get; set; }
    public bool IsExpired { get; set; }
    public BagStatus BagStatus { get; set; }
    public Guid? PreviousLocationId { get; set; }
    public string? PreviousLocationName { get; set; }
    public Guid RequestId { get; set; }
    public string RequestCode { get; set; } = string.Empty;
    public string PatientCode { get; set; } = string.Empty;
    public string PatientName { get; set; } = string.Empty;
    public string? DepartmentName { get; set; }
    public string? DoctorName { get; set; }
    public Guid ReturnedById { get; set; }
    public string? ReturnedByName { get; set; }
    public string ReturnReason { get; set; } = string.Empty;
    public bool Qualified { get; set; }
    public ReturnFinalAction FinalAction { get; set; }
    public DateTime ReturnedAt { get; set; }
    public bool AllowRestock { get; set; }
    public int PreviousRestockCount { get; set; }
    public int MaxRestockCount { get; set; }
    public int? MaxOutsideMinutesForRestock { get; set; }
    public double? MinutesSinceIssued { get; set; }
    public decimal MinTemp { get; set; }
    public decimal MaxTemp { get; set; }
    public string StorageTemperatureLabel { get; set; } = string.Empty;
    public bool RequiresMandatoryDiscard { get; set; }
    public List<string> MandatoryDiscardReasons { get; set; } = new List<string>();
    public List<string> ClinicalChecklistWarnings { get; set; } = new List<string>();
}

public class BloodReturnInspectionChecklistDto
{
    public bool IsBagIntact { get; set; }
    public bool IsLabelClear { get; set; }
    public bool IsTempInRange { get; set; }
    public bool IsOutsideTimeValid { get; set; }
    public bool IsUnusedFullVolume { get; set; }
}

public class ProcessBloodReturnRequest
{
    [Required(ErrorMessage = "Quyết định xử lý (action) là bắt buộc (RESTOCK hoặc DISCARD).")]
    public ReturnFinalAction Action { get; set; }

    public BloodReturnInspectionChecklistDto? Checklist { get; set; }

    public Guid? NewStorageLocationId { get; set; }

    [MaxLength(255, ErrorMessage = "Lý do tiêu hủy tối đa 255 ký tự.")]
    public string? DiscardReason { get; set; }
}

public class ProcessBloodReturnResponse
{
    public Guid ReturnId { get; set; }
    public string ReturnCode { get; set; } = string.Empty;
    public Guid? BloodReturnBatchId { get; set; }
    public string? BatchCode { get; set; }
    public ReturnBatchStatus? BatchStatus { get; set; }
    public Guid AllocationId { get; set; }
    public Guid BagId { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public string ComponentName { get; set; } = string.Empty;
    public string BloodType { get; set; } = string.Empty;
    public int VolumeMl { get; set; }
    public bool Qualified { get; set; }
    public ReturnFinalAction FinalAction { get; set; }
    public BagStatus BagStatus { get; set; }
    public AllocationStatus AllocationStatus { get; set; }
    public Guid? NewLocationId { get; set; }
    public string? NewLocationName { get; set; }
    public string? DiscardReason { get; set; }
    public Guid InspectedById { get; set; }
    public string? InspectedByName { get; set; }
    public DateTime ProcessedAt { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class CreateReturnBatchItemRequest
{
    [Required(ErrorMessage = "Mã barcode túi máu (bagCode) là bắt buộc.")]
    public string BagCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Lý do hoàn trả (returnReason) là bắt buộc.")]
    [MaxLength(255, ErrorMessage = "Lý do hoàn trả tối đa 255 ký tự.")]
    public string ReturnReason { get; set; } = string.Empty;

    public BloodReturnChecklistDto? Checklist { get; set; }
}

public class CreateAndDispatchReturnBatchRequest
{
    public Guid? DepartmentId { get; set; }

    [MaxLength(500, ErrorMessage = "Ghi chú lô hoàn trả tối đa 500 ký tự.")]
    public string? Notes { get; set; }

    [Required(ErrorMessage = "Danh sách túi máu hoàn trả (items) là bắt buộc.")]
    [MinLength(1, ErrorMessage = "Lô hoàn trả phải có ít nhất 1 túi máu.")]
    public List<CreateReturnBatchItemRequest> Items { get; set; } = new List<CreateReturnBatchItemRequest>();
}

public class ReceiveReturnBatchRequest
{
    [MaxLength(500, ErrorMessage = "Ghi chú tiếp nhận tối đa 500 ký tự.")]
    public string? Notes { get; set; }
}

public class ReturnBatchFilterDto
{
    [FromQuery(Name = "search")]
    public string? Search { get; set; }

    [FromQuery(Name = "status")]
    public string? Status { get; set; }

    [FromQuery(Name = "pageNumber")]
    public int PageNumber { get; set; } = 1;

    [FromQuery(Name = "pageSize")]
    public int PageSize { get; set; } = 20;
}

public class ReturnBatchItemDto
{
    public Guid ReturnId { get; set; }
    public string ReturnCode { get; set; } = string.Empty;
    public Guid AllocationId { get; set; }
    public Guid BagId { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public ComponentCode ComponentCode { get; set; }
    public string ComponentName { get; set; } = string.Empty;
    public string BloodType { get; set; } = string.Empty;
    public int VolumeMl { get; set; }
    public DateTime ExpiredAt { get; set; }
    public bool IsExpired { get; set; }
    public Guid RequestId { get; set; }
    public string RequestCode { get; set; } = string.Empty;
    public string PatientCode { get; set; } = string.Empty;
    public string PatientName { get; set; } = string.Empty;
    public string ReturnReason { get; set; } = string.Empty;
    public bool Qualified { get; set; }
    public ReturnFinalAction FinalAction { get; set; }
    public BagStatus BagStatus { get; set; }
    public DateTime ProcessedAt { get; set; }
    public bool AllowRestock { get; set; }
    public int PreviousRestockCount { get; set; }
    public int MaxRestockCount { get; set; }
    public int? MaxOutsideMinutesForRestock { get; set; }
    public decimal MinTemp { get; set; }
    public decimal MaxTemp { get; set; }
    public string StorageTemperatureLabel { get; set; } = string.Empty;
    public bool RequiresMandatoryDiscard { get; set; }
    public List<string> MandatoryDiscardReasons { get; set; } = new List<string>();
    public List<string> ClinicalChecklistWarnings { get; set; } = new List<string>();
}

public class ReturnBatchDto
{
    public Guid BatchId { get; set; }
    public string BatchCode { get; set; } = string.Empty;
    public ReturnBatchStatus Status { get; set; }
    public Guid DepartmentId { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public Guid? CreatedByUserId { get; set; }
    public string? CreatedByName { get; set; }
    public DateTime CreatedAt { get; set; }
    public Guid? DispatchedByUserId { get; set; }
    public string? DispatchedByName { get; set; }
    public DateTime? DispatchedAt { get; set; }
    public Guid? ReceivedByUserId { get; set; }
    public string? ReceivedByName { get; set; }
    public DateTime? ReceivedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? Notes { get; set; }
    public int TotalItems { get; set; }
    public int TotalVolumeMl { get; set; }
    public int PendingInspectionCount { get; set; }
    public int RestockedCount { get; set; }
    public int DiscardedCount { get; set; }
    public int CancelledCount { get; set; }
    public List<ReturnBatchItemDto> Items { get; set; } = new List<ReturnBatchItemDto>();
}

public class EligibleReturnBagDto
{
    public Guid AllocationId { get; set; }
    public Guid BagId { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public ComponentCode ComponentCode { get; set; }
    public string ComponentName { get; set; } = string.Empty;
    public string BloodType { get; set; } = string.Empty;
    public int VolumeMl { get; set; }
    public DateTime? ExpiredAt { get; set; }
    public bool IsExpired { get; set; }
    public Guid RequestId { get; set; }
    public string RequestCode { get; set; } = string.Empty;
    public string PatientCode { get; set; } = string.Empty;
    public string PatientName { get; set; } = string.Empty;
    public AllocationStatus AllocationStatus { get; set; }
    public BagStatus BagStatus { get; set; }
    public DateTime? IssuedAt { get; set; }
    public string? ReceivedByName { get; set; }
    public bool IsReceivedAtClinical { get; set; }
}

public class IneligibleReturnBagDto
{
    public Guid AllocationId { get; set; }
    public Guid BagId { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public string ComponentName { get; set; } = string.Empty;
    public string BloodType { get; set; } = string.Empty;
    public int VolumeMl { get; set; }
    public string RequestCode { get; set; } = string.Empty;
    public string PatientCode { get; set; } = string.Empty;
    public string PatientName { get; set; } = string.Empty;
    public AllocationStatus AllocationStatus { get; set; }
    public BagStatus BagStatus { get; set; }
    public string IneligibleReason { get; set; } = string.Empty;
}

public class EligibleReturnBagsResponse
{
    public List<EligibleReturnBagDto> EligibleBags { get; set; } = new List<EligibleReturnBagDto>();
    public List<IneligibleReturnBagDto> IneligibleBags { get; set; } = new List<IneligibleReturnBagDto>();
}
