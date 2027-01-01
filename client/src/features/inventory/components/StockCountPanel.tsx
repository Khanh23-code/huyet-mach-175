import { useMemo, useState } from 'react'
import { App, Button, Empty, Input, Modal, Select, Table } from 'antd'
import { EyeOutlined, PlusOutlined, ReloadOutlined, ScanOutlined } from '@ant-design/icons'
import Can from '@/features/auth/components/Can'
import { usePermission } from '@/features/auth/usePermission'
import { PERMISSIONS } from '@/config/permissions'
import { parseApiError } from '@/services/apiError'
import { SectionCard, StatusPill, type StatusPillTone } from '@/shared/components'
import { formatDateTime } from '@/shared/formatters/date'
import { storageZoneMeta } from '../stockFormat'
import { useCreateStockCount, useManagedLocations, useStockCountSessions } from '../stockHooks'
import type { StockCountSessionSummary, StockCountStatus } from '../stockTypes'
import StockCountWorkspace from './StockCountWorkspace'

const STATUS_META: Record<StockCountStatus, { label: string; tone: StatusPillTone }> = {
    IN_PROGRESS: { label: 'Đang kiểm kê', tone: 'info' },
    COMPLETED: { label: 'Đã chốt biên bản', tone: 'success' },
    CANCELLED: { label: 'Đã hủy', tone: 'neutral' },
}

export default function StockCountPanel() {
    const { message } = App.useApp()
    const { can } = usePermission()
    const [page, setPage] = useState(1)
    const [pageSize, setPageSize] = useState(10)
    const [statusFilter, setStatusFilter] = useState<string | undefined>()
    const [activeSessionId, setActiveSessionId] = useState<string | null>(null)
    const [createOpen, setCreateOpen] = useState(false)
    const [selectedLocationId, setSelectedLocationId] = useState<string>('ALL')
    const [createNotes, setCreateNotes] = useState('')

    const sessionsQuery = useStockCountSessions({
        status: statusFilter,
        pageNumber: page,
        pageSize,
    })
    const locationsQuery = useManagedLocations({ isActive: true, pageNumber: 1, pageSize: 100 })
    const createM = useCreateStockCount()

    const locationOptions = useMemo(() => {
        const items = locationsQuery.data?.items ?? []
        return [
            { value: 'ALL', label: 'Toàn bộ kho máu (tất cả các tủ đang dùng)' },
            ...items.map((l) => ({
                value: l.locationId,
                label: `${l.refrigeratorName} - ${l.shelfNumber} (${storageZoneMeta(l.zone).shortLabel} - ${l.currentBagsCount} túi)`,
            })),
        ]
    }, [locationsQuery.data])

    const handleCreateSession = async () => {
        try {
            const res = await createM.mutateAsync({
                locationId: selectedLocationId === 'ALL' ? null : selectedLocationId,
                notes: createNotes.trim() || undefined,
            })
            message.success(res.message || `Đã mở phiên kiểm kê ${res.sessionCode}.`)
            setCreateOpen(false)
            setCreateNotes('')
            setSelectedLocationId('ALL')
            setActiveSessionId(res.stockCountId)
        } catch (err) {
            message.error(parseApiError(err).message)
        }
    }

    return (
        <div style={{ display: 'grid', gap: 16 }}>
            {activeSessionId && (
                <StockCountWorkspace
                    key={activeSessionId}
                    stockCountId={activeSessionId}
                    canEdit={can(PERMISSIONS.INVENTORY_EDIT)}
                    onCloseView={() => setActiveSessionId(null)}
                />
            )}

            <SectionCard
                title="Phiên kiểm kê tồn kho theo mã túi máu"
                subtitle="Mở phiên kiểm kê theo tủ hoặc toàn kho, quét đối soát từng mã túi máu thực tế và lưu vĩnh viễn biên bản kiểm kê."
                extra={
                    <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                        <Select
                            allowClear
                            style={{ width: 175 }}
                            placeholder="Mọi trạng thái"
                            value={statusFilter}
                            onChange={(v) => {
                                setStatusFilter(v)
                                setPage(1)
                            }}
                            options={[
                                { value: 'IN_PROGRESS', label: 'Đang kiểm kê' },
                                { value: 'COMPLETED', label: 'Đã chốt biên bản' },
                                { value: 'CANCELLED', label: 'Đã hủy' },
                            ]}
                        />
                        <Button
                            icon={<ReloadOutlined spin={sessionsQuery.isFetching} />}
                            onClick={() => void sessionsQuery.refetch()}
                        >
                            Làm mới
                        </Button>
                        <Can do={PERMISSIONS.INVENTORY_EDIT}>
                            <Button type="primary" icon={<PlusOutlined />} onClick={() => setCreateOpen(true)}>
                                Mở phiên kiểm kê mới
                            </Button>
                        </Can>
                    </div>
                }
            >
                <Table<StockCountSessionSummary>
                    size="middle"
                    rowKey="stockCountId"
                    loading={sessionsQuery.isLoading}
                    dataSource={sessionsQuery.data?.items ?? []}
                    scroll={{ x: 960 }}
                    pagination={{
                        current: page,
                        pageSize,
                        total: sessionsQuery.data?.totalCount ?? 0,
                        showSizeChanger: true,
                        pageSizeOptions: ['10', '20', '50'],
                        showTotal: (t, [a, b]) => `Hiển thị ${a}–${b} / ${t} phiên kiểm kê`,
                        onChange: (p, ps) => {
                            setPage(ps !== pageSize ? 1 : p)
                            setPageSize(ps)
                        },
                    }}
                    locale={{
                        emptyText: (
                            <Empty
                                image={Empty.PRESENTED_IMAGE_SIMPLE}
                                description='Chưa có phiên kiểm kê nào. Bấm "Mở phiên kiểm kê mới" để bắt đầu đối soát.'
                            />
                        ),
                    }}
                    columns={[
                        {
                            title: 'Mã phiên',
                            dataIndex: 'sessionCode',
                            width: 155,
                            render: (v: string) => <span className="inv-mono" style={{ fontWeight: 700 }}>{v}</span>,
                        },
                        {
                            title: 'Phạm vi kiểm kê',
                            dataIndex: 'locationName',
                            render: (v: string, r) => (
                                <div>
                                    <b>{v}</b>
                                    {r.notes && (
                                        <div style={{ fontSize: 12, color: 'var(--c-text-muted)' }}>{r.notes}</div>
                                    )}
                                </div>
                            ),
                        },
                        {
                            title: 'Kết quả đối soát',
                            key: 'counts',
                            width: 270,
                            render: (_, r) => (
                                <div style={{ fontSize: 12, display: 'grid', gap: 2 }}>
                                    <div>
                                        Khớp: <b style={{ color: 'var(--c-success)' }}>{r.matchedBagsCount}</b> / {r.expectedBagsCount} túi dự kiến
                                    </div>
                                    <div style={{ color: 'var(--c-text-muted)' }}>
                                        Thiếu: <b style={{ color: r.missingBagsCount > 0 ? 'var(--c-warning)' : undefined }}>{r.missingBagsCount}</b>
                                        {' - '}Nhầm tủ: <b style={{ color: r.wrongLocationBagsCount > 0 ? 'var(--c-danger)' : undefined }}>{r.wrongLocationBagsCount}</b>
                                        {' - '}Ngoài DS: <b style={{ color: r.unexpectedBagsCount > 0 ? 'var(--c-danger)' : undefined }}>{r.unexpectedBagsCount}</b>
                                    </div>
                                </div>
                            ),
                        },
                        {
                            title: 'Người mở / Thời điểm',
                            key: 'started',
                            width: 175,
                            render: (_, r) => (
                                <div style={{ fontSize: 12 }}>
                                    <div>{r.startedByName}</div>
                                    <div style={{ color: 'var(--c-text-muted)' }}>{formatDateTime(r.startedAt)}</div>
                                </div>
                            ),
                        },
                        {
                            title: 'Trạng thái',
                            dataIndex: 'status',
                            width: 150,
                            render: (st: StockCountStatus) => {
                                const m = STATUS_META[st]
                                return <StatusPill tone={m.tone}>{m.label}</StatusPill>
                            },
                        },
                        {
                            title: 'Thao tác',
                            key: 'act',
                            width: 155,
                            align: 'right',
                            render: (_, r) => (
                                <Button
                                    size="small"
                                    type={r.status === 'IN_PROGRESS' ? 'primary' : 'default'}
                                    icon={r.status === 'IN_PROGRESS' ? <ScanOutlined /> : <EyeOutlined />}
                                    onClick={() => setActiveSessionId(r.stockCountId)}
                                >
                                    {r.status === 'IN_PROGRESS' ? 'Tiếp tục quét' : 'Xem biên bản'}
                                </Button>
                            ),
                        },
                    ]}
                />
            </SectionCard>

            <Modal
                open={createOpen}
                title="Mở phiên kiểm kê tồn kho mới"
                okText="Mở phiên kiểm kê"
                cancelText="Hủy"
                width={560}
                style={{ top: 24, paddingBottom: 24 }}
                okButtonProps={{ loading: createM.isPending }}
                onCancel={() => setCreateOpen(false)}
                onOk={() => void handleCreateSession()}
                destroyOnHidden
            >
                <div style={{ display: 'grid', gap: 12 }}>
                    <div>
                        <label style={{ display: 'block', fontSize: 13, fontWeight: 600, marginBottom: 4 }}>
                            Phạm vi kiểm kê *
                        </label>
                        <Select
                            style={{ width: '100%' }}
                            showSearch
                            optionFilterProp="label"
                            loading={locationsQuery.isLoading}
                            options={locationOptions}
                            value={selectedLocationId}
                            onChange={setSelectedLocationId}
                        />
                    </div>
                    <div>
                        <label style={{ display: 'block', fontSize: 13, fontWeight: 600, marginBottom: 4 }}>
                            Ghi chú đợt kiểm kê (tùy chọn)
                        </label>
                        <Input.TextArea
                            rows={2}
                            maxLength={500}
                            value={createNotes}
                            onChange={(e) => setCreateNotes(e.target.value)}
                            placeholder="VD: Kiểm kê định kỳ cuối tuần, đối soát tủ lạnh khối hồng cầu..."
                        />
                    </div>
                </div>
            </Modal>
        </div>
    )
}
