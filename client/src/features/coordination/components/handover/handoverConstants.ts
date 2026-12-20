import { BLOOD_GROUPS } from '@/features/inventory/stockFormat'
import { formatDateTime } from '@/shared/formatters/date'
import { printBatchLabelSlip } from '@/shared/utils/scanSound'
import type { HandoverSessionDto, HandoverSessionStatus } from '../../types'

export const COMPONENT_OPTIONS = [
    { value: 'ALL', label: 'Tất cả chế phẩm' },
    { value: 'PRBC', label: 'Hồng cầu lắng (PRBC)' },
    { value: 'PLT', label: 'Khối tiểu cầu (PLT)' },
    { value: 'FFP', label: 'Huyết tương (FFP)' },
    { value: 'WB', label: 'Máu toàn phần (WB)' },
]

export const BLOOD_GROUP_OPTIONS = [
    { value: 'ALL', label: 'Tất cả nhóm máu' },
    ...BLOOD_GROUPS.map((g) => ({ value: g, label: g })),
]

export const URGENCY_FILTER_OPTIONS = [
    { value: 'ALL', label: 'Tất cả mức khẩn' },
    { value: 'EMERGENCY', label: 'Cấp cứu' },
    { value: 'URGENT', label: 'Khẩn' },
    { value: 'ROUTINE', label: 'Thường quy' },
]

export const HANDED_OVER_STATUS_OPTIONS = [
    { value: 'ISSUED', label: 'Đã xuất kho bàn giao' },
    { value: 'TRANSFUSED', label: 'Đã truyền cho người bệnh' },
]

export function getSessionStatusBadge(status: HandoverSessionStatus): {
    label: string
    tone: 'info' | 'success' | 'warning' | 'danger' | 'primary'
} {
    switch (status) {
        case 'PREPARING':
            return { label: 'Đang quét đóng gói lô', tone: 'primary' }
        case 'DISPATCHED':
            return { label: 'Đã chốt xuất kho — Chờ Lâm sàng nhận', tone: 'info' }
        case 'RECEIVED':
            return { label: 'Lâm sàng đã nhận đủ lô', tone: 'success' }
        case 'CANCELLED':
            return { label: 'Đã hủy phiên', tone: 'warning' }
        case 'EXPIRED':
            return { label: 'Đã hết hạn', tone: 'danger' }
        default:
            return { label: 'Đang xử lý', tone: 'info' }
    }
}

export function printHandoverBatchSlip(batch: HandoverSessionDto): void {
    const code = batch.batchCode || batch.sessionCode
    printBatchLabelSlip({
        title: 'PHIẾU GIAO NHẬN LÔ MÁU XUẤT KHO',
        batchCode: code,
        metaRows: [
            { label: 'Mã lô (Barcode)', value: code },
            { label: 'Phiếu yêu cầu', value: batch.requestCode },
            { label: 'Người bệnh', value: `${batch.patientName} (${batch.patientCode}) - ${batch.patientBloodType}` },
            { label: 'Khoa / Bác sĩ', value: `${batch.departmentName || '—'} - ${batch.doctorName || '—'}` },
            { label: 'Thời gian chốt xuất', value: formatDateTime(batch.dispatchedAt || batch.createdAt) },
            { label: 'Tổng số túi trong lô', value: `${batch.totalItemsCount} túi` },
        ],
        items: batch.items.map((item) => ({
            barcode: item.barcode,
            detail: `${item.componentName} (${item.componentCode}) · ${item.bloodType} · ${item.volumeMl} ml`,
            extra: `HSD: ${formatDateTime(item.expiredAt)}`,
        })),
    })
}
