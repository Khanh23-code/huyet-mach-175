using System.ComponentModel.DataAnnotations;

namespace HuyetMach175.Modules.Clinical.DTOs.BloodCoordination;

public class AllocateBloodBagsRequest
{
    [Required(ErrorMessage = "Danh sách ID túi máu cần giữ chỗ không được để trống.")]
    [MinLength(1, ErrorMessage = "Vui lòng chọn ít nhất 1 túi máu để giữ chỗ.")]
    public List<Guid> BagIds { get; set; } = new List<Guid>();

    /// <summary>
    /// Cho phép ngoại lệ cấp cứu truyền RBC Rh(+) cho bệnh nhân Rh(-) (nam hoặc nữ > 50 tuổi, có xác nhận bác sĩ).
    /// </summary>
    public bool AllowEmergencyRhOverride { get; set; } = false;

    [MaxLength(255, ErrorMessage = "Lý do xác nhận ngoại lệ Rh(D) tối đa 255 ký tự.")]
    public string? EmergencyOverrideReason { get; set; }
}
