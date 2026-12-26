import { useState } from 'react'
import { Alert, Button, Input, Modal } from 'antd'
import { CheckCircleOutlined, CloseCircleOutlined } from '@ant-design/icons'
import { StatusPill } from '@/shared/components'
import { formatMl } from '@/shared/utils/volumePolicy'
import type { HandoverSessionDto } from '../../types'
import HandoverBatchItemsTable from './HandoverBatchItemsTable'

interface ActivePreparingBatchPanelProps {
    batch: HandoverSessionDto
    canApprove: boolean
    dispatchPending: boolean
    cancelPending: boolean
    onRequestCancel: (batch: HandoverSessionDto) => void
    onDispatch: () => void
    onPartialDispatch?: (reason: string) => void
}

export default function ActivePreparingBatchPanel({
    batch,
    canApprove,
    dispatchPending,
    cancelPending,
    onRequestCancel,
    onDispatch,
    onPartialDispatch,
}: ActivePreparingBatchPanelProps) {
    const [partialModalOpen, setPartialModalOpen] = useState(false)
    const [partialReason, setPartialReason] = useState('')

    const allActiveScanned =
        batch.totalItemsCount > 0 && batch.scannedItemsCount >= batch.totalItemsCount
    const canPartialDispatch =
        Boolean(onPartialDispatch) &&
        batch.scannedItemsCount > 0 &&
        batch.scannedItemsCount < batch.totalItemsCount

    const totalVolumeMl =
        batch.totalVolumeMl ?? batch.items.reduce((sum, i) => sum + i.volumeMl, 0)
    const scannedVolumeMl =
        batch.scannedVolumeMl ??
        batch.items.filter((i) => i.isScannedAtDispatch).reduce((sum, i) => sum + i.volumeMl, 0)

    return (
        <div
            className="handover-detail-box"
            style={{ borderColor: 'var(--c-primary)', background: 'var(--c-surface)' }}
        >
            <div className="handover-detail-box__header">
                <div>
                    <div className="handover-detail-box__eyebrow">Lô đang đóng gói (PREPARING)</div>
                    <div className="handover-detail-box__code">
                        {batch.batchCode} - {batch.requestCode}
                    </div>
                    <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)', marginTop: 2 }}>
                        NB: <strong>{batch.patientName}</strong> ({batch.patientCode}) -{' '}
                        {batch.departmentName || 'Khoa điều trị'} - Đã quét{' '}
                        <strong>
                            {batch.scannedItemsCount}/{batch.totalItemsCount}
                        </strong>{' '}
                        túi ({formatMl(scannedVolumeMl)} / {formatMl(totalVolumeMl)})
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
                    {canPartialDispatch && (
                        <Button
                            loading={dispatchPending}
                            disabled={!canApprove}
                            onClick={() => {
                                setPartialReason('Xuất đợt 1 theo chiến lược truyền từng đơn vị - giữ túi còn lại tại tủ kho')
                                setPartialModalOpen(true)
                            }}
                        >
                            Chốt xuất một phần ({batch.scannedItemsCount} túi)
                        </Button>
                    )}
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

            {batch.isExcessVolumeDispatchWarning && batch.excessVolumeDispatchWarning && (
                <Alert
                    type="warning"
                    showIcon
                    message="Cảnh báo thể tích xuất lô vượt yêu cầu"
                    description={batch.excessVolumeDispatchWarning}
                />
            )}

            <HandoverBatchItemsTable items={batch.items} />

            <Modal
                open={partialModalOpen}
                title={`Chốt xuất một phần lô ${batch.batchCode}`}
                okText={`Chốt xuất ${batch.scannedItemsCount} túi (${formatMl(scannedVolumeMl)})`}
                cancelText="Đóng"
                style={{ top: 24, paddingBottom: 24 }}
                okButtonProps={{
                    disabled: partialReason.trim().length < 3,
                    loading: dispatchPending,
                }}
                onCancel={() => setPartialModalOpen(false)}
                onOk={() => {
                    if (!onPartialDispatch || partialReason.trim().length < 3) return
                    onPartialDispatch(partialReason.trim())
                    setPartialModalOpen(false)
                }}
                destroyOnHidden
            >
                <div style={{ display: 'grid', gap: 10 }}>
                    <p style={{ margin: 0, fontSize: 'var(--text-sm)', color: 'var(--c-text-secondary)' }}>
                        Chỉ xuất <strong>{batch.scannedItemsCount} túi ({formatMl(scannedVolumeMl)})</strong> đã quét.{' '}
                        <strong>{batch.totalItemsCount - batch.scannedItemsCount} túi chưa quét</strong> sẽ giữ nguyên trạng thái giữ chỗ (RESERVED) tại tủ lạnh kho máu.
                    </p>
                    <Input.TextArea
                        rows={3}
                        maxLength={255}
                        showCount
                        value={partialReason}
                        onChange={(e) => setPartialReason(e.target.value)}
                        placeholder="Nhập lý do chốt xuất một phần..."
                    />
                </div>
            </Modal>
        </div>
    )
}
