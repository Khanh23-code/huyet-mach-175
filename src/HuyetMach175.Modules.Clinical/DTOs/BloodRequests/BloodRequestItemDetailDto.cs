using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Modules.Clinical.DTOs.BloodRequests;

public class BloodRequestItemDetailDto
{
    public Guid RequestItemId { get; set; }
    public Guid ComponentTypeId { get; set; }
    public ComponentCode ComponentCode { get; set; }
    public string ComponentName { get; set; } = string.Empty;
    public int RequestedUnits { get; set; }
    public int AllocatedUnits { get; set; }
    public int RequestedVolumeMl { get; set; }
    public int AllocatedVolumeMl { get; set; }
    public int RemainingVolumeMl { get; set; }
    public bool IsFulfilledWithinTolerance { get; set; }
    public bool IsFulfilled { get; set; }
}
