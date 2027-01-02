using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Clinical.DTOs.BloodRequests;

namespace HuyetMach175.Modules.Clinical.DTOs.BloodCoordination;

public class CoordinationQueueItemDto
{
    public Guid RequestId { get; set; }
    public string RequestCode { get; set; } = string.Empty;
    public string? DepartmentName { get; set; }
    public string? DoctorName { get; set; }
    public Guid? PatientId { get; set; }
    public string PatientCode { get; set; } = string.Empty;
    public string PatientName { get; set; } = string.Empty;
    public string? PatientGender { get; set; }
    public DateOnly? PatientDateOfBirth { get; set; }
    public BloodType? PatientBloodType { get; set; }
    public RhFactor? PatientRh { get; set; }
    public bool HasRecentTransfusionOrPregnancy { get; set; }
    public IssuanceMode IssuanceMode { get; set; }
    public string IssuanceModeText { get; set; } = string.Empty;
    public string? PhysicianEmergencyApproval { get; set; }
    public UrgencyLevel UrgencyLevel { get; set; }
    public RequestStatus Status { get; set; }
    public int TotalRequestedUnits { get; set; }
    public int TotalAllocatedUnits { get; set; }
    public int TotalRequestedVolumeMl { get; set; }
    public int TotalAllocatedVolumeMl { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<BloodRequestItemDetailDto> Items { get; set; } = new List<BloodRequestItemDetailDto>();
}
