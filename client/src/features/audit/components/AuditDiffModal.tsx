import { Descriptions, Modal } from 'antd'
import { StatusPill } from '@/shared/components'
import { formatDateTime } from '@/shared/formatters/date'
import type { AuditLogItem } from '../types'

interface AuditDiffModalProps {
    item: AuditLogItem | null
    onClose: () => void
}

function formatJson(raw?: string | null): string {
    if (!raw) return '(Không có dữ liệu)'
    try {
        return JSON.stringify(JSON.parse(raw), null, 2)
    } catch {
        return raw
    }
}

export default function AuditDiffModal({ item, onClose }: AuditDiffModalProps) {
    return (
        <Modal
            open={Boolean(item)}
            onCancel={onClose}
            footer={null}
            width={760}
            style={{ top: 24, paddingBottom: 24 }}
            title={item ? `Chi tiết nhật ký kiểm toán - ${item.tableName}` : 'Chi tiết nhật ký kiểm toán'}
            destroyOnHidden
        >
            {item && (
                <div style={{ display: 'grid', gap: 16 }}>
                    <Descriptions size="small" bordered column={2}>
                        <Descriptions.Item label="Thời điểm">
                            {formatDateTime(item.createdAt)}
                        </Descriptions.Item>
                        <Descriptions.Item label="Hành động">
                            <StatusPill tone={item.actionType === 'DELETE' ? 'danger' : item.actionType === 'INSERT' ? 'success' : 'info'} dot={false}>
                                {item.actionType}
                            </StatusPill>
                        </Descriptions.Item>
                        <Descriptions.Item label="Bảng dữ liệu">
                            <code>{item.tableName}</code>
                        </Descriptions.Item>
                        <Descriptions.Item label="Record ID">
                            <code>{item.recordId}</code>
                        </Descriptions.Item>
                        <Descriptions.Item label="Người thực hiện">
                            {item.performedByName
                                ? `${item.performedByName} (${item.performedByUsername || '—'})`
                                : 'Hệ thống (Worker)'}
                        </Descriptions.Item>
                        <Descriptions.Item label="Địa chỉ IP">
                            <code>{item.ipAddress || '—'}</code>
                        </Descriptions.Item>
                        {item.correlationId && (
                            <Descriptions.Item label="Mã truy vết (Correlation ID)" span={2}>
                                <code>{item.correlationId}</code>
                            </Descriptions.Item>
                        )}
                        <Descriptions.Item label="Lý do / Mô tả" span={2}>
                            {item.changeReason || '—'}
                        </Descriptions.Item>
                    </Descriptions>

                    <div style={{ display: 'grid', gridTemplateColumns: 'minmax(0, 1fr) minmax(0, 1fr)', gap: 12 }}>
                        <div>
                            <div style={{ fontWeight: 600, marginBottom: 6, color: 'var(--c-text-secondary)' }}>
                                Trạng thái cũ (OldState)
                            </div>
                            <pre
                                style={{
                                    margin: 0,
                                    padding: 12,
                                    borderRadius: 8,
                                    background: 'var(--c-surface-muted)',
                                    border: '1px solid var(--c-border)',
                                    maxHeight: 320,
                                    overflow: 'auto',
                                    fontSize: 12,
                                }}
                            >
                                {formatJson(item.oldState)}
                            </pre>
                        </div>
                        <div>
                            <div style={{ fontWeight: 600, marginBottom: 6, color: 'var(--c-text-secondary)' }}>
                                Trạng thái mới (NewState)
                            </div>
                            <pre
                                style={{
                                    margin: 0,
                                    padding: 12,
                                    borderRadius: 8,
                                    background: 'var(--c-surface-muted)',
                                    border: '1px solid var(--c-border)',
                                    maxHeight: 320,
                                    overflow: 'auto',
                                    fontSize: 12,
                                }}
                            >
                                {formatJson(item.newState)}
                            </pre>
                        </div>
                    </div>
                </div>
            )}
        </Modal>
    )
}
