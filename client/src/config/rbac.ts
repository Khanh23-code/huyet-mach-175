import type { RoleCode } from '@/types/user'

export const ROLE_META: Record<RoleCode, { label: string; desc: string }> = {
    CLIN_DOCTOR: {
        label: 'Bác sĩ Lâm sàng',
        desc: 'Lập, gửi, hủy y lệnh yêu cầu máu và theo dõi trạng thái cấp phát',
    },
    CLIN_NURSE: {
        label: 'Điều dưỡng Lâm sàng',
        desc: 'Nhận bàn giao túi máu, xác nhận truyền máu tại giường và lập phiếu hoàn trả',
    },
    SCREENING_DOCTOR: {
        label: 'Bác sĩ Khám sàng lọc',
        desc: 'Xem tờ khai, khám sàng lọc lâm sàng và kết luận đạt/không đạt hiến máu',
    },
    PHLEBOTOMIST: {
        label: 'KTV Tiếp nhận & Lấy máu',
        desc: 'Tiếp nhận tình nguyện viên, nhập sinh hiệu/test nhanh và thực hiện phiên lấy máu',
    },
    INVENTORY_TECH: {
        label: 'KTV Kho & Điều phối máu',
        desc: 'Tiếp nhận túi máu, quản lý kho tủ lạnh, điều phối xuất lô, kiểm định hoàn trả và đề xuất tiêu hủy',
    },
    LAB_TECH: {
        label: 'KTV Xét nghiệm',
        desc: 'Thực hiện và ghi nhận kết quả xét nghiệm sàng lọc vi sinh (TTI) và định nhóm máu',
    },
    PROCESSING_TECH: {
        label: 'KTV Điều chế chế phẩm',
        desc: 'Thực hiện phân tách máu toàn phần thành các chế phẩm máu',
    },
    BB_HEAD: {
        label: 'Trưởng khoa / KTV trưởng NHM',
        desc: 'Duyệt kết quả xét nghiệm, duyệt giải phóng kho, duyệt biên bản hủy và cấu hình chế phẩm y khoa',
    },
    MGT: {
        label: 'Ban Giám đốc / Quản lý',
        desc: 'Xem báo cáo, phê duyệt chiến dịch và biên bản tiêu hủy',
    },
    SYS: {
        label: 'Quản trị hệ thống',
        desc: 'Quản trị người dùng, phân quyền, cấu hình y khoa và nhật ký kiểm toán',
    },
}

export const ROLE_CODES = Object.keys(ROLE_META) as RoleCode[]

export const SYSTEM_ROLE_CODES: readonly string[] = ['SYS']

/**
 * Chỉ dùng để đặt nhãn + thứ tự cột. `key` phải khớp enum PermissionAction ở BE
 * (VIEW / EDIT / APPROVE / CANCEL). Module KHÔNG còn hard-code ở FE:
 * danh sách module lấy hoàn toàn từ bảng `permissions` qua API.
 */
export const ACTIONS = [
    { key: 'VIEW', label: 'Xem' },
    { key: 'EDIT', label: 'Tạo / Sửa' },
    { key: 'APPROVE', label: 'Duyệt' },
    { key: 'CANCEL', label: 'Hủy / Từ chối' },
] as const

export type ActionKey = (typeof ACTIONS)[number]['key']

export interface SodConflictRule {
    maker: string
    checker: string
    reason: string
}

/**
 * Ma trận xung đột Phân tách nhiệm vụ (SoD) — đồng bộ 1-1 với BE SodConflictRules.cs.
 * Không cho phép gán đồng thời cả quyền Maker và Checker vào chung một vai trò.
 */
export const SOD_CONFLICT_PAIRS: readonly SodConflictRule[] = [
    {
        maker: 'LAB_EDIT',
        checker: 'LAB_APPROVE',
        reason: 'Người nhập kết quả xét nghiệm không được đồng thời phê duyệt kết quả xét nghiệm.',
    },
    {
        maker: 'LAB_EDIT',
        checker: 'INVENTORY_APPROVE',
        reason: 'Người nhập kết quả xét nghiệm không được đồng thời duyệt giải phóng túi máu vào kho.',
    },
    {
        maker: 'DISPOSAL_EDIT',
        checker: 'DISPOSAL_APPROVE',
        reason: 'Người lập biên bản đề xuất tiêu hủy không được đồng thời phê duyệt tiêu hủy.',
    },
    {
        maker: 'CAMPAIGN_EDIT',
        checker: 'CAMPAIGN_APPROVE',
        reason: 'Người lập đề xuất chiến dịch hiến máu không được đồng thời phê duyệt chiến dịch.',
    },
    {
        maker: 'BLOOD_REQUEST_EDIT',
        checker: 'BLOOD_REQUEST_APPROVE',
        reason: 'Người lập y lệnh yêu cầu máu (Lâm sàng) không được đồng thời tự duyệt, giữ chỗ và xuất kho cấp phát máu (Ngân hàng máu).',
    },
    {
        maker: 'BLOOD_RETURN_EDIT',
        checker: 'BLOOD_RETURN_APPROVE',
        reason: 'Người lập phiếu hoàn trả máu (Lâm sàng) không được đồng thời tự kiểm định tái nhập kho hoặc xử lý túi máu hoàn trả (Ngân hàng máu).',
    },
]

export function findSodConflicts(permissionCodes: Iterable<string>): SodConflictRule[] {
    const codeSet = new Set<string>()
    for (const c of permissionCodes) {
        codeSet.add(c.toUpperCase())
    }
    return SOD_CONFLICT_PAIRS.filter(
        (rule) => codeSet.has(rule.maker) && codeSet.has(rule.checker),
    )
}
