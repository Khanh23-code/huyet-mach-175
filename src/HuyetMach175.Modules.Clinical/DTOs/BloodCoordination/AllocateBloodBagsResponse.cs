using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Modules.Clinical.DTOs.BloodCoordination;

public class AllocateBloodBagsResponse
{
    public Guid RequestId { get; set; }
    public string RequestCode { get; set; } = string.Empty;
    public Guid RequestItemId { get; set; }
    public int AllocatedCount { get; set; }
    public int AllocatedVolumeMl { get; set; }
    public int ItemAllocatedUnits { get; set; }
    public int ItemRequestedUnits { get; set; }
    public int ItemAllocatedVolumeMl { get; set; }
    public int ItemRequestedVolumeMl { get; set; }
    public bool ItemIsFulfilledWithinTolerance { get; set; }
    public string VolumeSeverity { get; set; } = string.Empty;
    public decimal DeviationPercent { get; set; }
    public string? VolumeNote { get; set; }
    public RequestStatus RequestStatus { get; set; }
    public int CurrentStep { get; set; }
    public List<AllocatedBagSummaryDto> AllocatedBags { get; set; } = new List<AllocatedBagSummaryDto>();
}
