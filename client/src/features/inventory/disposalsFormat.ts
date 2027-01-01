import type { StatusPillTone } from '@/shared/components'
import type { DisposalMethod, DisposalReason, DisposalStatus } from './disposalsTypes'

export const REASON_OPTIONS: { value: DisposalReason; label: string }[] = [
    { value: 'INFECTIOUS_POSITIVE', label: 'Dương tính bệnh truyền nhiễm' },
    { value: 'EXPIRED', label: 'Hết hạn sử dụng' },
    { value: 'HEMOLYSIS', label: 'Máu tán huyết / biến chất' },
    { value: 'DAMAGED_BAG', label: 'Hỏng túi / rò rỉ' },
    { value: 'COLD_CHAIN_BREACH', label: 'Vi phạm dây chuyền lạnh' },
    { value: 'OTHER', label: 'Lý do khác' },
]

export const STATUS_OPTIONS: { value: DisposalStatus; label: string }[] = [
    { value: 'PENDING_APPROVAL', label: 'Chờ phê duyệt' },
    { value: 'APPROVED', label: 'Đã phê duyệt (chờ tiêu hủy)' },
    { value: 'DISPOSED', label: 'Đã tiêu hủy' },
    { value: 'REJECTED', label: 'Từ chối tiêu hủy' },
    { value: 'CANCELLED', label: 'Đã hủy yêu cầu' },
]

export const STATUS_COLOR: Record<DisposalStatus, string> = {
    PENDING_APPROVAL: 'gold',
    APPROVED: 'blue',
    DISPOSED: 'green',
    REJECTED: 'red',
    CANCELLED: 'default',
}

export const DISPOSAL_METHOD_OPTIONS: { value: DisposalMethod; label: string }[] = [
    { value: 'AUTOCLAVE', label: 'Hấp tiệt trùng (Autoclave)' },
    { value: 'INCINERATION', label: 'Đốt lò tiêu hủy y tế' },
    { value: 'LICENSED_CONTRACTOR', label: 'Bàn giao đơn vị xử lý chất thải y tế' },
    { value: 'OTHER', label: 'Phương pháp khác' },
]

export const DISPOSAL_STATUS_TONE: Record<DisposalStatus, StatusPillTone> = {
    PENDING_APPROVAL: 'warning',
    APPROVED: 'info',
    DISPOSED: 'success',
    REJECTED: 'danger',
    CANCELLED: 'neutral',
}