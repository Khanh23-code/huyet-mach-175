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

    /// <summary>
    /// Lý do xác nhận bắt buộc khi tổng thể tích giữ chỗ rơi vào Tầng 2 (thừa ngoài biên độ chuẩn hoặc giữ chỗ từng phần).
    /// </summary>
    [MaxLength(255, ErrorMessage = "Lý do chênh lệch thể tích tối đa 255 ký tự.")]
    public string? VarianceReason { get; set; }

    /// <summary>
    /// Ngoại lệ Cấp cứu (Tầng 3): cho phép vượt giới hạn cứng Tầng 1 đối với phiếu EMERGENCY.
    /// </summary>
    public bool AllowEmergencyVolumeOverride { get; set; } = false;

    [MaxLength(255, ErrorMessage = "Lý do vượt ngưỡng thể tích cấp cứu tối đa 255 ký tự.")]
    public string? EmergencyVolumeOverrideReason { get; set; }

    /// <summary>
    /// KTV xác nhận chốt đủ dòng y lệnh khi tổng thể tích đạt biên độ chấp nhận theo quy cách túi kín (90%–99%, riêng PLT 85%–99%).
    /// </summary>
    public bool MarkAsFulfilledWithinTolerance { get; set; } = false;
}
