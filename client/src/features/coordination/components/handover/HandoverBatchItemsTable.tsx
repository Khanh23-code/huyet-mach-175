import { useMemo } from 'react'
import { Table } from 'antd'
import type { ColumnsType } from 'antd/es/table'
import { CheckCircleOutlined } from '@ant-design/icons'
import { BloodGroupTag, StatusPill } from '@/shared/components'
import { formatDateTime } from '@/shared/formatters/date'
import type { HandoverSessionItemDto } from '../../types'

interface HandoverBatchItemsTableProps {
    items: HandoverSessionItemDto[]
    showExpiryInComponent?: boolean
}

export default function HandoverBatchItemsTable({
    items,
    showExpiryInComponent = true,
}: HandoverBatchItemsTableProps) {
    const columns: ColumnsType<HandoverSessionItemDto> = useMemo(
        () => [
            {
                title: 'MÃ TÚI MÁU',
                dataIndex: 'barcode',
                key: 'barcode',
                width: 190,
                render: (barcode: string) => <span className="handover-code-mono">{barcode}</span>,
            },
            {
                title: 'NHÓM MÁU',
                dataIndex: 'bloodType',
                key: 'bloodType',
                align: 'center',
                width: 95,
                render: (bt: string) => <BloodGroupTag value={bt} size="sm" />,
            },
            {
                title: 'CHẾ PHẨM / THỂ TÍCH',
                key: 'component',
                render: (_, item) => (
                    <div>
                        <div style={{ fontWeight: 600 }}>{item.componentName}</div>
                        <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                            {item.componentCode} · {item.volumeMl} ml
                            {showExpiryInComponent ? ` · HSD ${formatDateTime(item.expiredAt)}` : ''}
                        </div>
                    </div>
                ),
            },
            {
                title: 'VỊ TRÍ LẤY TỦ',
                dataIndex: 'locationName',
                key: 'locationName',
                render: (loc?: string | null) =>
                    loc ? <StatusPill tone="info" dot={false}>{loc}</StatusPill> : '—',
            },
            {
                title: 'TRẠNG THÁI QUÉT ĐÓNG LÔ',
                key: 'scanStatus',
                width: 210,
                render: (_, item) =>
                    item.isScannedAtDispatch ? (
                        <div>
                            <StatusPill tone="success">
                                <CheckCircleOutlined /> Đã quét vào lô
                            </StatusPill>
                            {item.scannedAt && (
                                <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)', marginTop: 2 }}>
                                    {formatDateTime(item.scannedAt)}
                                </div>
                            )}
                        </div>
                    ) : (
                        <StatusPill tone="warning">Chờ quét barcode</StatusPill>
                    ),
            },
        ],
        [showExpiryInComponent],
    )

    return (
        <Table<HandoverSessionItemDto>
            size="small"
            rowKey="allocationId"
            columns={columns}
            dataSource={items}
            pagination={false}
            rowClassName={(record) => (record.isScannedAtDispatch ? 'handover-row-matched' : '')}
        />
    )
}
