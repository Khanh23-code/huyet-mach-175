import { Button } from 'antd'
import { CheckCircleOutlined, CloseCircleOutlined } from '@ant-design/icons'
import { StatusPill } from '@/shared/components'
import type { HandoverSessionDto } from '../../types'
import HandoverBatchItemsTable from './HandoverBatchItemsTable'

interface ActivePreparingBatchPanelProps {
    batch: HandoverSessionDto
    canApprove: boolean
    dispatchPending: boolean
    cancelPending: boolean
    onRequestCancel: (batch: HandoverSessionDto) => void
    onDispatch: () => void
}

export default function ActivePreparingBatchPanel({
    batch,
    canApprove,
    dispatchPending,
    cancelPending,
    onRequestCancel,
    onDispatch,
}: ActivePreparingBatchPanelProps) {
    const allActiveScanned =
        batch.totalItemsCount > 0 && batch.scannedItemsCount >= batch.totalItemsCount

    return (
        <div className="handover-detail-box" style={{ borderColor: 'var(--c-primary)', background: 'var(--c-surface)' }}>
            <div className="handover-detail-box__header">
                <div>
                    <div className="handover-detail-box__eyebrow">Lô đang đóng gói (PREPARING)</div>
                    <div className="handover-detail-box__code">
                        {batch.batchCode} · {batch.requestCode}
                    </div>
                    <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)', marginTop: 2 }}>
                        NB: <strong>{batch.patientName}</strong> ({batch.patientCode}) ·{' '}
                        {batch.departmentName || 'Khoa điều trị'} · Đã quét{' '}
                        <strong>
                            {batch.scannedItemsCount}/{batch.totalItemsCount}
                        </strong>{' '}
                        túi
                    </div>
                </div>
                <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
                    <StatusPill tone={allActiveScanned ? 'success' : 'primary'}>
                        {allActiveScanned
                            ? 'Đã quét đủ túi'
                            : `Còn ${batch.totalItemsCount - batch.scannedItemsCount} túi chưa quét`}
                    </StatusPill>
                    <Button
                        danger
                        size="small"
                        icon={<CloseCircleOutlined />}
                        disabled={!canApprove || cancelPending}
                        onClick={() => onRequestCancel(batch)}
                    >
                        Hủy lô
                    </Button>
                    <Button
                        type="primary"
                        icon={<CheckCircleOutlined />}
                        loading={dispatchPending}
                        disabled={!canApprove || !allActiveScanned}
                        onClick={onDispatch}
                    >
                        Chốt xuất kho &amp; Tạo mã lô
                    </Button>
                </div>
            </div>

            <HandoverBatchItemsTable items={batch.items} />
        </div>
    )
}
