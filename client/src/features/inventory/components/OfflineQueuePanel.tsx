import { Alert, App, Button, Popconfirm, Space, Table } from 'antd'
import { DeleteOutlined, ReloadOutlined, SendOutlined } from '@ant-design/icons'
import { StatusPill } from '@/shared/components'
import { isOfflineExpired, removeExpiredOffline, removeOffline } from '../offlineQueue'
import { fmtDateTimeSec, statusMeta } from '../stockFormat'
import type { useOfflineSync } from '../stockHooks'
import type { OfflineTransition } from '../stockTypes'
import { BagStatusTag } from './StockBadges'

type Sync = ReturnType<typeof useOfflineSync>

export default function OfflineQueuePanel({ sync, canEdit }: { sync: Sync; canEdit: boolean }) {
    const { message } = App.useApp()
    const { items, busyId, syncing, syncOne, syncAll } = sync

    const expiredCount = items.filter((i) => isOfflineExpired(i)).length
    const validCount = items.length - expiredCount

    const handleSyncAll = async () => {
        const res = await syncAll()
        if (res.lockedByOtherTab) {
            message.warning('Một tab khác đang đồng bộ hàng đợi ngoại tuyến. Vui lòng chờ hoàn tất.')
        } else if (res.sent > 0) {
            message.success(`Đã gửi thành công ${res.sent} lệnh ngoại tuyến.`)
        }
    }

    const handleSyncOne = async (r: OfflineTransition) => {
        const ok = await syncOne(r)
        if (ok) {
            message.success(`Đã đồng bộ túi ${r.barcode}.`)
        }
    }

    return (
        <>
            <div className="disp-tools" style={{ justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8 }}>
                <span className="stk-muted">
                    Hàng đợi riêng theo tài khoản đang đăng nhập (hiệu lực tối đa 2 giờ, không tự động gửi mù).
                </span>
                <Space size={8}>
                    {expiredCount > 0 && (
                        <Button size="small" danger icon={<DeleteOutlined />} onClick={() => removeExpiredOffline()}>
                            Xóa lệnh hết hạn ({expiredCount})
                        </Button>
                    )}
                    <Popconfirm
                        title={`Xác nhận gửi ${validCount} lệnh ngoại tuyến hợp lệ lên máy chủ?`}
                        description="Hệ thống sẽ kiểm tra trạng thái gốc và phiên bản dữ liệu của từng túi trước khi cập nhật."
                        okText="Xác nhận gửi"
                        cancelText="Hủy"
                        disabled={!canEdit || validCount === 0 || syncing}
                        onConfirm={() => void handleSyncAll()}
                    >
                        <Button
                            type="primary"
                            icon={<SendOutlined />}
                            loading={syncing}
                            disabled={!canEdit || validCount === 0}
                        >
                            Xác nhận gửi tất cả ({validCount})
                        </Button>
                    </Popconfirm>
                </Space>
            </div>
            {!canEdit && (
                <Alert
                    type="warning"
                    showIcon
                    title="Bạn chỉ có quyền xem, không thể gửi lại lệnh."
                    style={{ marginBottom: 12 }}
                />
            )}
            <Table<OfflineTransition>
                size="middle"
                rowKey="id"
                dataSource={items}
                pagination={false}
                scroll={{ x: 780 }}
                locale={{ emptyText: 'Không có lệnh nào đang chờ gửi' }}
                columns={[
                    { title: 'Mã túi máu', dataIndex: 'barcode', render: (v: string) => <b className="inv-mono">{v}</b> },
                    {
                        title: 'Chuyển trạng thái',
                        key: 'transition',
                        render: (_: unknown, r) => (
                            <Space size={6} wrap>
                                {r.expectedCurrentStatus && (
                                    <>
                                        <BagStatusTag status={r.expectedCurrentStatus} label={statusMeta(r.expectedCurrentStatus).label} />
                                        <span>-&gt;</span>
                                    </>
                                )}
                                <BagStatusTag status={r.targetStatus} label={statusMeta(r.targetStatus).label} />
                            </Space>
                        ),
                    },
                    { title: 'Ghi nhận lúc', dataIndex: 'createdAt', width: 175, render: fmtDateTimeSec },
                    {
                        title: 'Tình trạng',
                        render: (_: unknown, r) => {
                            if (isOfflineExpired(r)) {
                                return <StatusPill tone="danger">Quá hạn 2 giờ (cần quét lại)</StatusPill>
                            }
                            if (r.error) {
                                return <StatusPill tone="danger" title={r.error}>Bị từ chối: {r.error}</StatusPill>
                            }
                            return <StatusPill tone="warning">Chờ xác nhận gửi</StatusPill>
                        },
                    },
                    {
                        title: '',
                        width: 185,
                        align: 'right',
                        render: (_: unknown, r) => {
                            const expired = isOfflineExpired(r)
                            return (
                                <div className="inv-actions" style={{ justifyContent: 'flex-end', flexWrap: 'nowrap' }}>
                                    <Popconfirm
                                        title={`Xác nhận gửi lệnh cho túi ${r.barcode}?`}
                                        okText="Gửi"
                                        cancelText="Hủy"
                                        disabled={!canEdit || expired}
                                        onConfirm={() => void handleSyncOne(r)}
                                    >
                                        <Button
                                            size="small"
                                            icon={<ReloadOutlined />}
                                            disabled={!canEdit || expired}
                                            loading={busyId === r.id}
                                        >
                                            Gửi lại
                                        </Button>
                                    </Popconfirm>
                                    <Popconfirm
                                        title="Xóa lệnh này khỏi hàng đợi?"
                                        okText="Xóa"
                                        cancelText="Hủy"
                                        onConfirm={() => removeOffline(r.id)}
                                    >
                                        <Button size="small" danger>Xóa</Button>
                                    </Popconfirm>
                                </div>
                            )
                        },
                    },
                ]}
            />
        </>
    )
}
