import { Alert, Button, Modal, Space, Tag, Typography } from 'antd'
import { ArrowRightOutlined, CheckCircleOutlined, ExclamationCircleFilled } from '@ant-design/icons'
import { useNavigate } from 'react-router-dom'
import { formatFullDateTimeVi, getModuleLabelVi } from '../format'
import { useNotificationActions, useUnacknowledgedCriticalAlerts } from '../useNotificationInbox'

export default function CriticalAlertModal() {
    const navigate = useNavigate()
    const { data } = useUnacknowledgedCriticalAlerts()
    const { acknowledgeAsync, isAcknowledging } = useNotificationActions()

    const items = data?.items ?? []
    const current = items[0] ?? null

    if (!current) return null

    const handleAckOnly = async () => {
        await acknowledgeAsync(current.id)
    }

    const handleAckAndGo = async () => {
        const targetPath = current.actionPath
        await acknowledgeAsync(current.id)
        if (targetPath) {
            navigate(targetPath)
        }
    }

    return (
        <Modal
            open
            closable={false}
            maskClosable={false}
            keyboard={false}
            centered={false}
            width={560}
            style={{ top: 24, paddingBottom: 24 }}
            title={
                <Space size={8}>
                    <ExclamationCircleFilled style={{ color: '#dc2626', fontSize: 20 }} />
                    <span style={{ color: '#b91c1c', fontWeight: 700 }}>
                        CẢNH BÁO KHẨN CẤP CẦN XÁC NHẬN
                    </span>
                    {items.length > 1 && (
                        <Tag color="red" style={{ marginInlineStart: 4 }}>
                            1 / {items.length} cảnh báo
                        </Tag>
                    )}
                </Space>
            }
            footer={
                <Space wrap style={{ justifyContent: 'flex-end', width: '100%' }}>
                    <Button
                        type={current.actionPath ? 'default' : 'primary'}
                        danger
                        icon={<CheckCircleOutlined />}
                        loading={isAcknowledging}
                        onClick={() => void handleAckOnly()}
                    >
                        Xác nhận đã tiếp nhận
                    </Button>
                    {current.actionPath && (
                        <Button
                            type="primary"
                            danger
                            icon={<ArrowRightOutlined />}
                            loading={isAcknowledging}
                            onClick={() => void handleAckAndGo()}
                        >
                            Xác nhận &amp; đi tới xử lý
                        </Button>
                    )}
                </Space>
            }
        >
            <div style={{ display: 'grid', gap: 14 }}>
                <Alert
                    type="error"
                    showIcon
                    title={current.title}
                    description={current.content}
                />

                <div
                    style={{
                        display: 'flex',
                        justifyContent: 'space-between',
                        flexWrap: 'wrap',
                        gap: 8,
                        fontSize: 13,
                        color: 'var(--c-text-secondary)',
                    }}
                >
                    <span>
                        Phân hệ: <strong>{getModuleLabelVi(current.sourceModule)}</strong>
                    </span>
                    <span>Thời điểm: {formatFullDateTimeVi(current.createdAt)}</span>
                </div>

                <Typography.Text type="secondary" style={{ fontSize: 12 }}>
                    Hệ thống sẽ lưu lại danh tính và thời điểm bạn xác nhận tiếp nhận cảnh báo này vào hồ sơ kiểm soát.
                </Typography.Text>
            </div>
        </Modal>
    )
}
