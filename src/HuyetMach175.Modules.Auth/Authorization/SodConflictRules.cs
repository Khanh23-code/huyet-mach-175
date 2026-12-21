namespace HuyetMach175.Modules.Auth.Authorization;

public sealed record SodConflictRule(
    string MakerPermission,
    string CheckerPermission,
    string Reason);

/// <summary>
/// Ma trận xung đột Phân tách nhiệm vụ (Separation of Duties - SoD) theo TT 26/2013/TT-BYT.
/// Không cho phép gán đồng thời cả quyền Lập/Thực hiện (Maker) và quyền Phê duyệt (Checker) vào chung một vai trò.
/// </summary>
public static class SodConflictRules
{
    public static readonly IReadOnlyList<SodConflictRule> ConflictPairs = new[]
    {
        new SodConflictRule(
            "LAB_EDIT",
            "LAB_APPROVE",
            "Người nhập kết quả xét nghiệm không được đồng thời phê duyệt kết quả xét nghiệm."),
        new SodConflictRule(
            "LAB_EDIT",
            "INVENTORY_APPROVE",
            "Người nhập kết quả xét nghiệm không được đồng thời duyệt giải phóng túi máu vào kho."),
        new SodConflictRule(
            "DISPOSAL_EDIT",
            "DISPOSAL_APPROVE",
            "Người lập biên bản đề xuất tiêu hủy không được đồng thời phê duyệt tiêu hủy."),
        new SodConflictRule(
            "CAMPAIGN_EDIT",
            "CAMPAIGN_APPROVE",
            "Người lập đề xuất chiến dịch hiến máu không được đồng thời phê duyệt chiến dịch."),
        new SodConflictRule(
            "BLOOD_REQUEST_EDIT",
            "BLOOD_REQUEST_APPROVE",
            "Người lập y lệnh yêu cầu máu (Lâm sàng) không được đồng thời tự duyệt, giữ chỗ và xuất kho cấp phát máu (Ngân hàng máu)."),
        new SodConflictRule(
            "BLOOD_RETURN_EDIT",
            "BLOOD_RETURN_APPROVE",
            "Người lập phiếu hoàn trả máu (Lâm sàng) không được đồng thời tự kiểm định tái nhập kho hoặc xử lý túi máu hoàn trả (Ngân hàng máu).")
    };

    public static List<SodConflictRule> FindConflicts(IEnumerable<string> permissionCodes)
    {
        var codeSet = new HashSet<string>(permissionCodes, StringComparer.OrdinalIgnoreCase);
        return ConflictPairs
            .Where(rule => codeSet.Contains(rule.MakerPermission) && codeSet.Contains(rule.CheckerPermission))
            .ToList();
    }
}
