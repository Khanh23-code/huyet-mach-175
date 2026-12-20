using System.ComponentModel.DataAnnotations;

namespace HuyetMach175.Modules.Clinical.DTOs.BloodRequests;

public class CancelBloodRequestDto
{
    [MaxLength(200, ErrorMessage = "Lý do hủy phiếu tối đa 200 ký tự.")]
    public string? CancelReason { get; set; }
}
