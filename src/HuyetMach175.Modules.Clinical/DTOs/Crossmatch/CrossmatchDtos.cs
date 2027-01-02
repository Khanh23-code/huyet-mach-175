using System.ComponentModel.DataAnnotations;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Modules.Clinical.DTOs.Crossmatch;

public class CrossmatchQueueFilterDto
{
    public string? Mode { get; set; } = "active";
    public string? Search { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public class CrossmatchQueueItemDto
{
    public Guid RequestId { get; set; }
    public string RequestCode { get; set; } = string.Empty;
    public Guid? PatientId { get; set; }
    public string PatientCode { get; set; } = string.Empty;
    public string PatientName { get; set; } = string.Empty;
    public string? PatientGender { get; set; }
    public DateOnly? PatientDateOfBirth { get; set; }
    public string PatientBloodGroupDisplay { get; set; } = string.Empty;
    public string? DepartmentName { get; set; }
    public string? DoctorName { get; set; }
    public UrgencyLevel UrgencyLevel { get; set; }
    public IssuanceMode IssuanceMode { get; set; }
    public string IssuanceModeText { get; set; } = string.Empty;
    public RequestStatus RequestStatus { get; set; }
    public bool HasRecentTransfusionOrPregnancy { get; set; }
    public DateTime CreatedAt { get; set; }

    public bool HasValidSample { get; set; }
    public string? ActiveSampleCode { get; set; }
    public DateTime? ActiveSampleExpiresAt { get; set; }
    public bool IsSampleExpired { get; set; }

    public bool HasImmunohematologyTest { get; set; }
    public string? ConfirmedBloodGroup { get; set; }
    public TestResult? AntibodyScreenResult { get; set; }
    public bool HasUnresolvedDiscrepancy { get; set; }

    public int TotalAllocatedBags { get; set; }
    public int CompatibleBagsCount { get; set; }
    public int Partial22CBagsCount { get; set; }
    public int IncompatibleBagsCount { get; set; }
    public int PendingCrossmatchBagsCount { get; set; }
    public bool NeedsRetrospectiveFollowup { get; set; }
}

public class PatientBloodSampleDto
{
    public Guid SampleId { get; set; }
    public string SampleCode { get; set; } = string.Empty;
    public Guid PatientId { get; set; }
    public Guid? RequestId { get; set; }
    public DateTime CollectedAt { get; set; }
    public DateTime ReceivedAt { get; set; }
    public string? ReceivedByName { get; set; }
    public bool HasRecentTransfusionOrPregnancy { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime RetentionUntil { get; set; }
    public PatientSampleCondition Condition { get; set; }
    public string ConditionText { get; set; } = string.Empty;
    public bool IsAcceptable { get; set; }
    public bool IsExpired { get; set; }
    public string? RejectionNotes { get; set; }
    public string? StorageLocationNote { get; set; }
}

public class PatientImmunohematologyTestDto
{
    public Guid TestId { get; set; }
    public Guid SampleId { get; set; }
    public string SampleCode { get; set; } = string.Empty;
    public Guid PatientId { get; set; }
    public Guid? RequestId { get; set; }
    public BloodType AboForward { get; set; }
    public BloodType AboReverse { get; set; }
    public BloodType ConfirmedBloodType { get; set; }
    public RhFactor ConfirmedRh { get; set; }
    public string ConfirmedBloodGroup { get; set; } = string.Empty;
    public TestResult AntibodyScreenResult { get; set; }
    public string AntibodyScreenResultText { get; set; } = string.Empty;
    public string? AntibodyDetails { get; set; }
    public bool HasHistoricalDiscrepancy { get; set; }
    public string? DiscrepancyNotes { get; set; }
    public bool IsHistoricalDiscrepancyResolved { get; set; }
    public string? PerformedByName { get; set; }
    public DateTime PerformedAt { get; set; }
    public string? Notes { get; set; }
}

public class CrossmatchTestDto
{
    public Guid CrossmatchId { get; set; }
    public Guid AllocationId { get; set; }
    public Guid RequestId { get; set; }
    public Guid BagId { get; set; }
    public string BagBarcode { get; set; } = string.Empty;
    public string BagBloodGroup { get; set; } = string.Empty;
    public string BagComponentName { get; set; } = string.Empty;
    public Guid SampleId { get; set; }
    public string SampleCode { get; set; } = string.Empty;
    public CrossmatchPhaseResult Saline22CResult { get; set; }
    public CrossmatchPhaseResult Incubation37CResult { get; set; }
    public CrossmatchPhaseResult AhgGelcardResult { get; set; }
    public CrossmatchPhaseResult AutoControlResult { get; set; }
    public CrossmatchOverallResult OverallResult { get; set; }
    public string OverallResultText { get; set; } = string.Empty;
    public bool IsRetrospective { get; set; }
    public DateTime? SegmentRetentionUntil { get; set; }
    public string? PerformedByName { get; set; }
    public DateTime PerformedAt { get; set; }
    public string? UpdatedByName { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? Notes { get; set; }
}

public class CrossmatchAllocationItemDto
{
    public Guid AllocationId { get; set; }
    public Guid BagId { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public string BagBloodGroup { get; set; } = string.Empty;
    public string ComponentName { get; set; } = string.Empty;
    public int VolumeMl { get; set; }
    public DateTime? BagExpiredAt { get; set; }
    public AllocationStatus AllocationStatus { get; set; }
    public BagStatus? BagStatus { get; set; }
    public DateTime ReservedAt { get; set; }
    public DateTime? IssuedAt { get; set; }
    public CrossmatchTestDto? LatestCrossmatch { get; set; }
    public bool CanDispatchNow { get; set; }
    public string? DispatchBlockReason { get; set; }
}

public class CrossmatchWorkspaceDto
{
    public Guid RequestId { get; set; }
    public string RequestCode { get; set; } = string.Empty;
    public Guid? PatientId { get; set; }
    public string PatientCode { get; set; } = string.Empty;
    public string PatientName { get; set; } = string.Empty;
    public string? PatientGender { get; set; }
    public DateOnly? PatientDateOfBirth { get; set; }
    public BloodType? PatientBloodType { get; set; }
    public RhFactor? PatientRh { get; set; }
    public string PatientBloodGroupDisplay { get; set; } = string.Empty;
    public string? PatientHistoricalBloodGroup { get; set; }
    public bool PatientHasIrregularAntibody { get; set; }
    public string? PatientHistoryNotes { get; set; }
    public string? DepartmentName { get; set; }
    public string? DoctorName { get; set; }
    public UrgencyLevel UrgencyLevel { get; set; }
    public IssuanceMode IssuanceMode { get; set; }
    public string IssuanceModeText { get; set; } = string.Empty;
    public RequestStatus RequestStatus { get; set; }
    public bool HasRecentTransfusionOrPregnancy { get; set; }
    public string? PhysicianEmergencyApproval { get; set; }
    public string? Diagnosis { get; set; }
    public DateTime CreatedAt { get; set; }

    public List<PatientBloodSampleDto> Samples { get; set; } = new();
    public List<PatientImmunohematologyTestDto> ImmunohematologyTests { get; set; } = new();
    public List<CrossmatchAllocationItemDto> Allocations { get; set; } = new();
}

public class CreatePatientSampleRequest
{
    [Required(ErrorMessage = "Mã phiếu yêu cầu máu (requestId) là bắt buộc.")]
    public Guid RequestId { get; set; }

    [Required(ErrorMessage = "Thời điểm lấy mẫu máu bệnh nhân (collectedAt) là bắt buộc.")]
    public DateTime CollectedAt { get; set; }

    [Required(ErrorMessage = "Tình trạng mẫu máu (condition) là bắt buộc.")]
    public PatientSampleCondition Condition { get; set; } = PatientSampleCondition.ACCEPTABLE;

    public bool? HasRecentTransfusionOrPregnancy { get; set; }

    [MaxLength(300, ErrorMessage = "Lý do từ chối mẫu tối đa 300 ký tự.")]
    public string? RejectionNotes { get; set; }

    [MaxLength(150, ErrorMessage = "Vị trí lưu mẫu 7 ngày tối đa 150 ký tự.")]
    public string? StorageLocationNote { get; set; }
}

public class RecordImmunohematologyTestRequest
{
    [Required(ErrorMessage = "Mã phiếu yêu cầu máu (requestId) là bắt buộc.")]
    public Guid RequestId { get; set; }

    [Required(ErrorMessage = "Mã ống mẫu máu bệnh nhân (sampleId) là bắt buộc.")]
    public Guid SampleId { get; set; }

    [Required(ErrorMessage = "Kết quả ABO phương pháp hồng cầu mẫu là bắt buộc.")]
    public BloodType AboForward { get; set; }

    [Required(ErrorMessage = "Kết quả ABO phương pháp huyết thanh mẫu là bắt buộc.")]
    public BloodType AboReverse { get; set; }

    [Required(ErrorMessage = "Kết quả yếu tố Rh(D) là bắt buộc.")]
    public RhFactor ConfirmedRh { get; set; }

    [Required(ErrorMessage = "Kết quả sàng lọc kháng thể bất thường là bắt buộc.")]
    public TestResult AntibodyScreenResult { get; set; } = TestResult.NEGATIVE;

    [MaxLength(300, ErrorMessage = "Chi tiết kháng thể bất thường tối đa 300 ký tự.")]
    public string? AntibodyDetails { get; set; }

    public bool ResolveHistoricalDiscrepancy { get; set; }

    [MaxLength(500, ErrorMessage = "Ghi chú xử lý bất đồng tối đa 500 ký tự.")]
    public string? DiscrepancyNotes { get; set; }

    [MaxLength(500, ErrorMessage = "Ghi chú chuyên môn tối đa 500 ký tự.")]
    public string? Notes { get; set; }
}

public class RecordCrossmatchTestRequest
{
    [Required(ErrorMessage = "Mã lượt giữ chỗ/cấp phát (allocationId) là bắt buộc.")]
    public Guid AllocationId { get; set; }

    [Required(ErrorMessage = "Mã ống mẫu máu bệnh nhân (sampleId) là bắt buộc.")]
    public Guid SampleId { get; set; }

    [Required(ErrorMessage = "Kết quả môi trường nước muối 22°C là bắt buộc.")]
    public CrossmatchPhaseResult Saline22CResult { get; set; }

    [Required(ErrorMessage = "Kết quả môi trường ủ 37°C là bắt buộc.")]
    public CrossmatchPhaseResult Incubation37CResult { get; set; }

    [Required(ErrorMessage = "Kết quả môi trường AHG / Gelcard là bắt buộc.")]
    public CrossmatchPhaseResult AhgGelcardResult { get; set; }

    [Required(ErrorMessage = "Kết quả ống tự chứng là bắt buộc.")]
    public CrossmatchPhaseResult AutoControlResult { get; set; }

    [MaxLength(500, ErrorMessage = "Ghi chú tối đa 500 ký tự.")]
    public string? Notes { get; set; }
}
