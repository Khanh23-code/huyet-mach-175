import { Alert, Input, Modal } from 'antd'
import type { HandoverSessionDto } from '../../types'

interface CancelHandoverSessionModalProps {
    session: HandoverSessionDto | null
    reason: string
    loading: boolean
    onReasonChange: (value: string) => void
    onConfirm: () => void
    onCancel: () => void
}

export default function CancelHandoverSessionModal({
    session,
    reason,
    loading,
    onReasonChange,
    onConfirm,
    onCancel,
}: CancelHandoverSessionModalProps) {
    const code = session?.batchCode || session?.sessionCode || ''

    return (
        <Modal
            title={session ? `Hủy lô bàn giao ${code}` : 'Hủy lô bàn giao'}
            open={Boolean(session)}
            onCancel={() => {
                if (!loading) onCancel()
            }}
            onOk={onConfirm}
            okText="Xác nhận hủy"
            cancelText="Đóng"
            okButtonProps={{ danger: true, loading }}
        >
            <div style={{ display: 'grid', gap: 12 }}>
                <Alert
                    type="info"
                    showIcon
                    message="Túi máu giữ nguyên trạng thái giữ chỗ"
                    description="Khi hủy lô, toàn bộ túi máu vẫn giữ nguyên giữ chỗ cho phiếu yêu cầu để mở lại lô mới sau."
                />
                <Input.TextArea
                    rows={3}
                    maxLength={255}
                    showCount
                    placeholder="Nhập lý do hủy lô (không bắt buộc)..."
                    value={reason}
                    onChange={(e) => onReasonChange(e.target.value)}
                />
            </div>
        </Modal>
    )
}
