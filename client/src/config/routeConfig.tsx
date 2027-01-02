import type { ReactNode } from 'react'
import {
    CalendarOutlined,
    HeartOutlined,
    SettingOutlined,
    TeamOutlined,
    InboxOutlined,
    FileTextOutlined,
    BarChartOutlined,
} from '@ant-design/icons'
import { PERMISSIONS, type PermissionRequirement } from './permissions'

export interface RouteItem {
    key: string
    label: string
    path: string
    requiredPermission?: PermissionRequirement
}

export interface RouteGroup {
    key: string
    label: string
    icon: ReactNode
    /** Mở sẵn khi vào trang. */
    defaultOpen?: boolean
    /** Điều kiện riêng cho cả nhóm (tùy chọn, ngoài điều kiện của từng mục con). */
    requiredPermission?: PermissionRequirement
    children: RouteItem[]
}

export const HOME_PATH = '/'

export const ROUTE_GROUPS: RouteGroup[] = [
    {
        key: 'account',
        label: 'Tài khoản',
        icon: <TeamOutlined />,
        children: [
            { key: 'profile', label: 'Hồ sơ cá nhân', path: '/account/profile' },
            { key: 'notifications', label: 'Trung tâm thông báo', path: '/account/notifications' },
        ],
    },
    {
        // W1: Tiếp đón & Sàng lọc
        key: 'reception',
        label: 'Tiếp nhận & Sàng lọc',
        icon: <HeartOutlined />,
        defaultOpen: true,
        children: [
            { key: 'queue', label: 'Hàng chờ tiếp nhận', path: '/btd/queue', requiredPermission: PERMISSIONS.APPOINTMENTS_VIEW },
            { key: 'screening', label: 'Khám sàng lọc', path: '/btd/screening', requiredPermission: PERMISSIONS.SCREENING_VIEW },
            { key: 'sessions', label: 'Phiên lấy máu', path: '/btd/sessions', requiredPermission: PERMISSIONS.SESSION_VIEW },
        ],
    },
    {
        // W2: Túi máu & Kho
        key: 'inventory',
        label: 'Túi máu & Kho',
        icon: <InboxOutlined />,
        defaultOpen: true,
        children: [
            { key: 'bag-intake', label: 'Tiếp nhận túi máu', path: '/inventory/intake', requiredPermission: PERMISSIONS.INVENTORY_EDIT },
            { key: 'bag-scan', label: 'Quét vòng đời túi máu', path: '/inventory/scan', requiredPermission: PERMISSIONS.INVENTORY_VIEW },
            { key: 'stock', label: 'Tồn kho & kiểm kê', path: '/inventory/stock', requiredPermission: PERMISSIONS.INVENTORY_VIEW },
            { key: 'lab-tests', label: 'Xét nghiệm túi máu', path: '/inventory/lab-tests', requiredPermission: PERMISSIONS.LAB_VIEW },
            {
                key: 'crossmatch',
                label: 'Xét nghiệm hòa hợp',
                path: '/inventory/crossmatch',
                requiredPermission: [PERMISSIONS.LAB_VIEW, PERMISSIONS.BLOOD_REQUEST_APPROVE],
            },
            { key: 'processing', label: 'Điều chế chế phẩm', path: '/inventory/processing', requiredPermission: PERMISSIONS.PROCESSING_VIEW },
            { key: 'disposals', label: 'Xử lý hủy túi máu', path: '/inventory/disposals', requiredPermission: PERMISSIONS.DISPOSAL_VIEW },
            { key: 'disposal-approvals', label: 'Phê duyệt biên bản hủy', path: '/inventory/disposal-approvals', requiredPermission: PERMISSIONS.DISPOSAL_APPROVE },
            { key: 'expiry-alerts', label: 'Cảnh báo cận hạn', path: '/inventory/expiring', requiredPermission: PERMISSIONS.INVENTORY_VIEW },
        ],
    },
    {
        // W3: Lâm sàng (Yêu cầu máu & Hoàn trả)
        key: 'clinical',
        label: 'Yêu cầu máu (Lâm sàng)',
        icon: <FileTextOutlined />,
        defaultOpen: true,
        children: [
            { key: 'clinical-requests', label: 'Lập phiếu & Theo dõi', path: '/clinical/requests', requiredPermission: PERMISSIONS.BLOOD_REQUEST_VIEW },
            {
                key: 'clinical-handovers',
                label: 'Nhận & truyền túi máu',
                path: '/clinical/handovers',
                requiredPermission: [PERMISSIONS.BLOOD_HANDOVER_EDIT, PERMISSIONS.TRANSFUSION_EDIT],
            },
            { key: 'clinical-returns', label: 'Hoàn trả túi máu', path: '/clinical/returns', requiredPermission: PERMISSIONS.BLOOD_RETURN_EDIT },
        ],
    },
    {
        // W4: Điều phối Kho máu (Ngân hàng máu)
        key: 'coordination',
        label: 'Điều phối Kho máu',
        icon: <BarChartOutlined />,
        defaultOpen: true,
        children: [
            {
                key: 'supply-demand',
                label: 'Bảng Cung – Cầu',
                path: '/coordination/supply-demand',
                requiredPermission: PERMISSIONS.BLOOD_REQUEST_APPROVE,
            },
            {
                key: 'coordination-queue',
                label: 'Hàng đợi yêu cầu',
                path: '/coordination/queue',
                requiredPermission: PERMISSIONS.BLOOD_REQUEST_APPROVE,
            },
            {
                key: 'coordination-handover',
                label: 'Bàn giao cấp phát',
                path: '/coordination/handover',
                requiredPermission: PERMISSIONS.BLOOD_REQUEST_APPROVE,
            },
            {
                key: 'returns-scan',
                label: 'Tiếp nhận hoàn trả',
                path: '/inventory/returns',
                requiredPermission: PERMISSIONS.BLOOD_RETURN_APPROVE,
            },
        ],
    },
    {
        key: 'campaigns',
        label: 'Điểm hiến & Lịch slot',
        icon: <CalendarOutlined />,
        defaultOpen: true,
        children: [
            // MGT / BBNK / DON: theo dõi điểm hiến; MGT thấy thêm khu vực duyệt đề xuất
            { key: 'site-list', label: 'Điểm hiến máu & Lịch slot', path: '/campaigns/sites', requiredPermission: PERMISSIONS.CAMPAIGN_VIEW },
            // BBNK: tạo / gửi đề xuất
            { key: 'site-proposals', label: 'Đề xuất lịch & điểm hiến', path: '/campaigns/proposals', requiredPermission: PERMISSIONS.CAMPAIGN_EDIT },
        ],
    },
    {
        key: 'system',
        label: 'Quản trị hệ thống',
        icon: <SettingOutlined />,
        defaultOpen: true,
        children: [
            {
                key: 'users',
                label: 'Người dùng & Phân quyền',
                path: '/admin/users',
                requiredPermission: [PERMISSIONS.USERS_VIEW, PERMISSIONS.ROLES_VIEW],
            },
            {
                key: 'audit-logs',
                label: 'Nhật ký kiểm toán',
                path: '/admin/audit-logs',
                requiredPermission: PERMISSIONS.AUDIT_VIEW,
            },
            // TODO: parameters, donation-sites, integrations: thêm khi có trang + mã quyền
        ],
    },
]

/** Lấy 1 mục theo key (dùng trong router để gắn `requiredPermission`). */
export function findRouteItem(key: string): RouteItem {
    for (const group of ROUTE_GROUPS) {
        const item = group.children.find((c) => c.key === key)
        if (item) return item
    }
    throw new Error(`routeConfig: không có route với key "${key}"`)
}

/** Lọc menu theo quyền; nhóm không còn mục con nào thì bị loại. */
export function filterRouteGroups(
    groups: RouteGroup[],
    canAccess: (required?: PermissionRequirement) => boolean,
): RouteGroup[] {
    return groups
        .filter((g) => canAccess(g.requiredPermission))
        .map((g) => ({ ...g, children: g.children.filter((c) => canAccess(c.requiredPermission)) }))
        .filter((g) => g.children.length > 0)
}