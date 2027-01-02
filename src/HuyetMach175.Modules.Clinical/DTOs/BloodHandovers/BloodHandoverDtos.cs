using System.ComponentModel.DataAnnotations;
using HuyetMach175.Api.Data.Enums;
using Microsoft.AspNetCore.Mvc;

namespace HuyetMach175.Modules.Clinical.DTOs.BloodHandovers;

public class PendingHandoverSessionFilterDto
{
    [FromQuery(Name = "sessionCode")]
    public string? SessionCode { get; set; }

    [FromQuery(Name = "requestCode")]
    public string? RequestCode { get; set; }

    [FromQuery(Name = "doctorId")]
    public Guid? DoctorId { get; set; }

    [FromQuery(Name = "doctorName")]
    public string? DoctorName { get; set; }
}

public class CreateHandoverSessionRequest
{
    [Required(ErrorMessage = "Danh sách mã vạch túi máu (barcodes) là bắt buộc.")]
    [MinLength(1, ErrorMessage = "Phiên bàn giao phải có ít nhất 1 túi máu.")]
    public List<string> Barcodes { get; set; } = new List<string>();

    public Guid? RequestId { get; set; }

    [Range(3, 5, ErrorMessage = "Thời gian chờ xác nhận (timeoutMinutes) phải nằm trong khoảng 3 đến 5 phút.")]
    public int TimeoutMinutes { get; set; } = 5;
}

public class ConfirmHandoverSessionRequest
{
    [Required(ErrorMessage = "Danh sách mã vạch quét xác nhận (scannedBarcodes) là bắt buộc.")]
    [MinLength(1, ErrorMessage = "Phải quét ít nhất 1 mã vạch túi máu để xác nhận bàn giao.")]
    public List<string> ScannedBarcodes { get; set; } = new List<string>();

    public string? ExpectedPatientCode { get; set; }
}

public class CancelHandoverSessionRequest
{
    [MaxLength(255, ErrorMessage = "Lý do hủy phiên tối đa 255 ký tự.")]
    public string? CancelReason { get; set; }
}

public class OpenHandoverBatchRequest
{
    [Required(ErrorMessage = "Mã phiếu yêu cầu (requestId) là bắt buộc.")]
    public Guid RequestId { get; set; }

    public List<string>? Barcodes { get; set; }

    [Range(3, 15, ErrorMessage = "Thời gian chuẩn bị lô bàn giao (timeoutMinutes) phải nằm trong khoảng 3 đến 15 phút.")]
    public int TimeoutMinutes { get; set; } = 5;

    [MaxLength(500, ErrorMessage = "Ghi chú tối đa 500 ký tự.")]
    public string? Notes { get; set; }
}

public class ScanBagForDispatchRequest
{
    [Required(ErrorMessage = "Mã barcode túi máu (bagCode) là bắt buộc.")]
    public string BagCode { get; set; } = string.Empty;
}

public class DispatchHandoverBatchRequest
{
    public bool AllowPartialDispatch { get; set; } = false;

    [MaxLength(255, ErrorMessage = "Lý do chốt xuất một phần tối đa 255 ký tự.")]
    public string? PartialDispatchReason { get; set; }

    [Range(3, 5, ErrorMessage = "Thời gian chờ xác nhận lô bàn giao (timeoutMinutes) phải nằm trong khoảng 3 đến 5 phút.")]
    public int TimeoutMinutes { get; set; } = 5;

    [MaxLength(500, ErrorMessage = "Ghi chú tối đa 500 ký tự.")]
    public string? Notes { get; set; }
}

public class ConfirmReceiveHandoverBatchRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Số lượng túi xác nhận vật lý (confirmedBagCount) phải lớn hơn 0.")]
    public int? ConfirmedBagCount { get; set; }

    public string? ExpectedPatientCode { get; set; }
}

public class HandoverSessionItemDto
{
    public Guid AllocationId { get; set; }
    public Guid BagId { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public Guid ComponentTypeId { get; set; }
    public ComponentCode ComponentCode { get; set; }
    public string ComponentName { get; set; } = string.Empty;
    public string BloodType { get; set; } = string.Empty;
    public int VolumeMl { get; set; }
    public DateTime ExpiredAt { get; set; }
    public BagStatus BagStatus { get; set; }
    public string? LocationName { get; set; }
    public bool IsScannedAtDispatch { get; set; }
    public DateTime? ScannedAt { get; set; }
}

public class HandoverSessionDto
{
    public Guid HandoverSessionId { get; set; }
    public string SessionCode { get; set; } = string.Empty;
    public string BatchCode { get; set; } = string.Empty;
    public HandoverSessionStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DispatchedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public int RemainingSeconds { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? Notes { get; set; }
    public string? CancelReason { get; set; }
    public Guid InitiatedById { get; set; }
    public string? InitiatedByName { get; set; }
    public Guid? DispatchedById { get; set; }
    public string? DispatchedByName { get; set; }
    public Guid? ConfirmedById { get; set; }
    public string? ConfirmedByName { get; set; }
    public Guid? CancelledById { get; set; }
    public string? CancelledByName { get; set; }
    public Guid RequestId { get; set; }
    public string RequestCode { get; set; } = string.Empty;
    public Guid? DoctorId { get; set; }
    public string? DoctorName { get; set; }
    public string? DepartmentName { get; set; }
    public bool IsOwnRequest { get; set; }
    public UrgencyLevel UrgencyLevel { get; set; }
    public IssuanceMode IssuanceMode { get; set; }
    public string IssuanceModeText { get; set; } = string.Empty;
    public string PatientCode { get; set; } = string.Empty;
    public string PatientName { get; set; } = string.Empty;
    public string PatientBloodType { get; set; } = string.Empty;
    public RequestStatus RequestStatus { get; set; }
    public int CurrentStep { get; set; }
    public int TotalItemsCount { get; set; }
    public int ScannedItemsCount { get; set; }
    public int TotalVolumeMl { get; set; }
    public int ScannedVolumeMl { get; set; }
    public int RequestTotalRequestedVolumeMl { get; set; }
    public bool IsExcessVolumeDispatchWarning { get; set; }
    public string? ExcessVolumeDispatchWarning { get; set; }
    public List<HandoverSessionItemDto> Items { get; set; } = new List<HandoverSessionItemDto>();
}

public class TransfusionScanDto
{
    public Guid AllocationId { get; set; }
    public Guid BagId { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public Guid ComponentTypeId { get; set; }
    public ComponentCode ComponentCode { get; set; }
    public string ComponentName { get; set; } = string.Empty;
    public string BloodType { get; set; } = string.Empty;
    public int VolumeMl { get; set; }
    public DateTime ExpiredAt { get; set; }
    public bool IsExpired { get; set; }
    public BagStatus BagStatus { get; set; }
    public Guid RequestId { get; set; }
    public string RequestCode { get; set; } = string.Empty;
    public string PatientName { get; set; } = string.Empty;
    public string PatientCode { get; set; } = string.Empty;
    public string PatientBloodType { get; set; } = string.Empty;
    public string? DepartmentName { get; set; }
    public string? DoctorName { get; set; }
    public bool IsOwnRequest { get; set; }
    public DateTime? IssuedAt { get; set; }
    public string? ReceivedByName { get; set; }
}

public class ConfirmTransfusionRequest
{
    [Required(ErrorMessage = "Mã vạch túi máu (barcode) là bắt buộc.")]
    public string Barcode { get; set; } = string.Empty;

    public Guid? AllocationId { get; set; }

    [Required(ErrorMessage = "Mã người bệnh đối soát (expectedPatientCode) là bắt buộc.")]
    public string ExpectedPatientCode { get; set; } = string.Empty;
}

public class ConfirmTransfusionResponse
{
    public Guid BagId { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public BagStatus BagStatus { get; set; }
    public Guid AllocationId { get; set; }
    public Guid RequestId { get; set; }
    public string RequestCode { get; set; } = string.Empty;
    public string PatientCode { get; set; } = string.Empty;
    public string PatientName { get; set; } = string.Empty;
    public string PatientBloodType { get; set; } = string.Empty;
    public string BloodType { get; set; } = string.Empty;
    public string ComponentName { get; set; } = string.Empty;
    public Guid ConfirmedById { get; set; }
    public string? ConfirmedByName { get; set; }
    public DateTime TransfusedAt { get; set; }
}

public class ReservedHandoverBagDto
{
    public Guid AllocationId { get; set; }
    public Guid BagId { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public Guid ComponentTypeId { get; set; }
    public ComponentCode ComponentCode { get; set; }
    public string ComponentName { get; set; } = string.Empty;
    public string BloodType { get; set; } = string.Empty;
    public int VolumeMl { get; set; }
    public DateTime ExpiredAt { get; set; }
    public bool IsExpired { get; set; }
    public string? LocationName { get; set; }
    public DateTime ReservedAt { get; set; }
    public DateTime? ReservationExpiresAt { get; set; }
    public string? ReservedByName { get; set; }
    public Guid? ActiveSessionId { get; set; }
    public string? ActiveSessionCode { get; set; }
    public CrossmatchOverallResult? CrossmatchStatus { get; set; }
    public string CrossmatchStatusText { get; set; } = string.Empty;
    public bool CanDispatchByCrossmatch { get; set; }
    public string? CrossmatchBlockReason { get; set; }
}

public class ReservedHandoverRequestDto
{
    public Guid RequestId { get; set; }
    public string RequestCode { get; set; } = string.Empty;
    public RequestStatus RequestStatus { get; set; }
    public UrgencyLevel UrgencyLevel { get; set; }
    public IssuanceMode IssuanceMode { get; set; }
    public string IssuanceModeText { get; set; } = string.Empty;
    public string PatientCode { get; set; } = string.Empty;
    public string PatientName { get; set; } = string.Empty;
    public string PatientBloodType { get; set; } = string.Empty;
    public string? DepartmentName { get; set; }
    public string? DoctorName { get; set; }
    public DateTime CreatedAt { get; set; }
    public int TotalReservedBags { get; set; }
    public int TotalReservedVolumeMl { get; set; }
    public int TotalRequestedVolumeMl { get; set; }
    public int ReadyForSessionCount { get; set; }
    public int InPendingSessionCount { get; set; }
    public List<ReservedHandoverBagDto> Bags { get; set; } = new List<ReservedHandoverBagDto>();
}

public class IssuedHandoverBagFilterDto
{
    public string? Status { get; set; }
    public string? Search { get; set; }
    public string? ComponentType { get; set; }
    public string? BloodType { get; set; }
    public string? RhFactor { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public class IssuedHandoverBagDto
{
    public Guid BagId { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public string BloodGroup { get; set; } = string.Empty;
    public string ComponentTypeCode { get; set; } = string.Empty;
    public string ComponentTypeName { get; set; } = string.Empty;
    public int VolumeMl { get; set; }
    public DateTime CollectedAt { get; set; }
    public DateTime ExpiredAt { get; set; }
    public string Status { get; set; } = string.Empty;
    public Guid RequestId { get; set; }
    public string RequestCode { get; set; } = string.Empty;
    public string PatientCode { get; set; } = string.Empty;
    public string PatientName { get; set; } = string.Empty;
    public string? DepartmentName { get; set; }
    public string? IssuedByName { get; set; }
    public DateTime? IssuedAt { get; set; }
    public string? ReceivedByName { get; set; }
}
