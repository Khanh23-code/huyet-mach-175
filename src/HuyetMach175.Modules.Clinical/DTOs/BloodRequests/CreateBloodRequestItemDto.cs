using System.ComponentModel.DataAnnotations;

namespace HuyetMach175.Modules.Clinical.DTOs.BloodRequests;

public class CreateBloodRequestItemDto
{
    [Required(ErrorMessage = "Mã loại chế phẩm máu là bắt buộc.")]
    public Guid ComponentTypeId { get; set; }

    /// <summary>
    /// Thể tích yêu cầu theo ml (50–5000 ml). Ưu tiên dùng trường này thay cho số túi.
    /// </summary>
    [Range(0, 5000, ErrorMessage = "Thể tích yêu cầu phải nằm trong khoảng 50 đến 5000 ml.")]
    public int RequestedVolumeMl { get; set; }

    /// <summary>
    /// Số lượng túi ước tính (tương thích ngược; nếu chỉ truyền RequestedVolumeMl sẽ tự ước tính theo quy cách chuẩn).
    /// </summary>
    [Range(0, 100, ErrorMessage = "Số lượng đơn vị ước tính phải từ 0 đến 100.")]
    public int RequestedUnits { get; set; }
}
