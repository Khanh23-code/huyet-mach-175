import { useEffect, useState } from 'react'
import { Alert, App, Button, Empty, Input, InputNumber, Modal, Popconfirm, Select, Space, Table, Tooltip } from 'antd'
import {
    AlertOutlined,
    CheckCircleOutlined,
    DashboardOutlined,
    DeleteOutlined,
    EditOutlined,
    EyeOutlined,
    PlusOutlined,
    SearchOutlined,
} from '@ant-design/icons'
import Can from '@/features/auth/components/Can'
import { usePermission } from '@/features/auth/usePermission'
import { PERMISSIONS } from '@/config/permissions'
import { parseApiError } from '@/services/apiError'
import { SectionCard, StatusPill } from '@/shared/components'
import { formatDateTime } from '@/shared/formatters/date'
import { STORAGE_ZONE_OPTIONS, storageZoneMeta } from '../stockFormat'
import {
    useColdChainIncidents,
    useDeleteLocation,
    useManagedLocations,
    useResolveColdChainIncident,
} from '../stockHooks'
import type { ColdChainExcursionIncident, StorageLocation, StorageZone } from '../types'
import StorageLocationFormModal from './StorageLocationFormModal'
import LocationBagsModal from './LocationBagsModal'
import LocationTemperatureModal from './LocationTemperatureModal'
import QuarantineExcursionModal from './QuarantineExcursionModal'

const DEFAULT_PAGE_SIZE = 10

export default function StorageLocationsPanel() {
    const { message } = App.useApp()
    const { can } = usePermission()
    const [keyword, setKeyword] = useState('')
    const [search, setSearch] = useState('')
    const [zone, setZone] = useState<StorageZone | undefined>()
    const [isActive, setIsActive] = useState<boolean | undefined>()
    const [page, setPage] = useState(1)
    const [pageSize, setPageSize] = useState(DEFAULT_PAGE_SIZE)
    const [editing, setEditing] = useState<StorageLocation | null>(null)
    const [formOpen, setFormOpen] = useState(false)
    const [viewing, setViewing] = useState<StorageLocation | null>(null)
    const [tempModalLoc, setTempModalLoc] = useState<StorageLocation | null>(null)
    const [excursionTarget, setExcursionTarget] = useState<{
        location: StorageLocation
        observedTemp?: number
    } | null>(null)
    const [resolvingIncident, setResolvingIncident] = useState<ColdChainExcursionIncident | null>(null)
    const [postRepairTemp, setPostRepairTemp] = useState<number | null>(null)
    const [resolutionNotes, setResolutionNotes] = useState('')

    const del = useDeleteLocation()
    const incidentsQuery = useColdChainIncidents()
    const resolveM = useResolveColdChainIncident()

    useEffect(() => {
        const t = setTimeout(() => {
            setSearch(keyword.trim())
            setPage(1)
        }, 400)
        return () => clearTimeout(t)
    }, [keyword])

    const { data, isLoading, isFetching } = useManagedLocations({
        search: search || undefined,
        zone,
        isActive,
        pageNumber: page,
        pageSize,
    })

    const openForm = (l: StorageLocation | null) => {
        setEditing(l)
        setFormOpen(true)
    }

    const remove = async (l: StorageLocation) => {
        try {
            await del.mutateAsync(l.locationId)
            message.success(
                `Đã xử lý yêu cầu xóa "${l.refrigeratorName} - ${l.shelfNumber}". Tủ từng có lịch sử sẽ chuyển sang ngừng sử dụng.`,
            )
        } catch (e) {
            message.error(parseApiError(e).message)
        }
    }

    const handleResolveIncident = async () => {
        if (!resolvingIncident) return
        if (postRepairTemp === null || !Number.isFinite(postRepairTemp)) {
            message.warning('Vui lòng nhập nhiệt độ đo lại của tủ sau khi khắc phục.')
            return
        }
        if (!resolutionNotes.trim()) {
            message.warning('Vui lòng nhập ghi chú kết quả khắc phục sự cố.')
            return
        }
        try {
            const res = await resolveM.mutateAsync({
                incidentId: resolvingIncident.incidentId,
                body: {
                    postRepairTemperature: postRepairTemp,
                    resolutionNotes: resolutionNotes.trim(),
                },
            })
            message.success(res.message || `Đã đóng biên bản sự cố ${res.incidentCode}.`)
            setResolvingIncident(null)
            setPostRepairTemp(null)
            setResolutionNotes('')
        } catch (e) {
            message.error(parseApiError(e).message)
        }
    }

    const incidents = incidentsQuery.data ?? []

    return (
        <div style={{ display: 'grid', gap: 16 }}>
            <SectionCard>
                <div className="disp-tools" style={{ justifyContent: 'space-between' }}>
                    <div className="disp-tools" style={{ marginBottom: 0 }}>
                        <Input
                            style={{ width: 280 }}
                            prefix={<SearchOutlined />}
                            placeholder="Tìm tên tủ, mã ngăn..."
                            value={keyword}
                            onChange={(e) => setKeyword(e.target.value)}
                            allowClear
                        />
                        <Select
                            style={{ width: 250 }}
                            allowClear
                            placeholder="Mọi phân khu"
                            value={zone}
                            onChange={(v) => {
                                setZone(v)
                                setPage(1)
                            }}
                            options={STORAGE_ZONE_OPTIONS}
                        />
                        <Select
                            style={{ width: 170 }}
                            allowClear
                            placeholder="Mọi trạng thái"
                            value={isActive}
                            onChange={(v) => {
                                setIsActive(v)
                                setPage(1)
                            }}
                            options={[
                                { value: true, label: 'Đang sử dụng' },
                                { value: false, label: 'Ngừng sử dụng' },
                            ]}
                        />
                    </div>
                    <Can do={PERMISSIONS.INVENTORY_EDIT}>
                        <Button type="primary" icon={<PlusOutlined />} onClick={() => openForm(null)}>
                            Thêm tủ / ngăn
                        </Button>
                    </Can>
                </div>

                <Table<StorageLocation>
                    size="middle"
                    rowKey="locationId"
                    loading={isLoading || isFetching}
                    dataSource={data?.items ?? []}
                    scroll={{ x: 1120 }}
                    locale={{ emptyText: 'Chưa có tủ lưu trữ nào' }}
                    pagination={{
                        current: page,
                        pageSize,
                        total: data?.totalCount ?? 0,
                        showSizeChanger: true,
                        pageSizeOptions: ['10', '20', '50', '100'],
                        showTotal: (t, [a, b]) => `Hiển thị ${a}–${b} / ${t} vị trí`,
                        onChange: (p, ps) => {
                            setPage(ps !== pageSize ? 1 : p)
                            setPageSize(ps)
                        },
                    }}
                    columns={[
                        {
                            title: 'Tên tủ',
                            dataIndex: 'refrigeratorName',
                            render: (v: string, l) => (
                                <div>
                                    <b>{v}</b>
                                    {l.hasOpenExcursion && (
                                        <div style={{ marginTop: 4 }}>
                                            <StatusPill tone="danger">Đang có sự cố chuỗi lạnh</StatusPill>
                                        </div>
                                    )}
                                </div>
                            ),
                        },
                        { title: 'Ngăn / kệ', dataIndex: 'shelfNumber', width: 110 },
                        {
                            title: 'Phân khu',
                            dataIndex: 'zone',
                            width: 225,
                            render: (z: StorageZone) => {
                                const meta = storageZoneMeta(z)
                                return (
                                    <StatusPill tone={meta.tone} dot={false}>
                                        {meta.label}
                                    </StatusPill>
                                )
                            },
                        },
                        {
                            title: 'Nhiệt độ chuẩn / Đo gần nhất',
                            key: 'temp',
                            width: 195,
                            render: (_: unknown, l) => (
                                <div style={{ fontSize: 12 }}>
                                    <div>
                                        Chuẩn: <b>{l.targetTemperature}°C</b>
                                    </div>
                                    {l.latestRecordedTemperature != null ? (
                                        <div style={{ marginTop: 2 }}>
                                            <StatusPill tone={l.latestTempOutOfRange ? 'danger' : 'success'} dot={false}>
                                                Đo: {l.latestRecordedTemperature}°C
                                            </StatusPill>
                                        </div>
                                    ) : (
                                        <div style={{ color: 'var(--c-text-muted)' }}>Chưa ghi sổ nhiệt độ</div>
                                    )}
                                </div>
                            ),
                        },
                        {
                            title: 'Số túi / Sức chứa',
                            dataIndex: 'currentBagsCount',
                            width: 140,
                            align: 'right',
                            render: (v: number, l) => {
                                const atCap = l.maxCapacity != null && v >= l.maxCapacity
                                return (
                                    <span
                                        style={{
                                            color: atCap ? 'var(--c-danger)' : undefined,
                                            fontWeight: atCap ? 600 : undefined,
                                        }}
                                    >
                                        {l.maxCapacity != null ? `${v} / ${l.maxCapacity}` : v}
                                    </span>
                                )
                            },
                        },
                        {
                            title: 'Cận hạn',
                            dataIndex: 'expiringSoonBagsCount',
                            width: 85,
                            align: 'right',
                            render: (v: number) => (v > 0 ? <b style={{ color: 'var(--c-danger)' }}>{v}</b> : v),
                        },
                        {
                            title: 'Trạng thái',
                            width: 145,
                            render: (_: unknown, l) => {
                                const atCap = l.maxCapacity != null && l.currentBagsCount >= l.maxCapacity
                                return (
                                    <Space size={6} wrap>
                                        <StatusPill tone={l.isActive ? 'success' : 'neutral'}>
                                            {l.isActive ? 'Đang dùng' : 'Ngừng dùng'}
                                        </StatusPill>
                                        {(l.isFull || atCap) && <StatusPill tone="warning">Đầy</StatusPill>}
                                    </Space>
                                )
                            },
                        },
                        {
                            title: '',
                            width: 210,
                            align: 'right',
                            render: (_: unknown, l) => (
                                <div className="inv-actions" style={{ justifyContent: 'flex-end', flexWrap: 'nowrap' }}>
                                    <Tooltip title="Nhật ký & Ghi nhiệt độ tủ">
                                        <Button
                                            size="small"
                                            icon={<DashboardOutlined />}
                                            onClick={() => setTempModalLoc(l)}
                                        />
                                    </Tooltip>
                                    <Can do={PERMISSIONS.INVENTORY_EDIT}>
                                        <Tooltip title="Phong tỏa hàng loạt do sự cố chuỗi lạnh">
                                            <Button
                                                size="small"
                                                danger
                                                icon={<AlertOutlined />}
                                                onClick={() => setExcursionTarget({ location: l })}
                                            />
                                        </Tooltip>
                                    </Can>
                                    <Tooltip title="Xem túi máu trong tủ">
                                        <Button size="small" icon={<EyeOutlined />} onClick={() => setViewing(l)} />
                                    </Tooltip>
                                    <Can do={PERMISSIONS.INVENTORY_EDIT}>
                                        <Tooltip title="Sửa">
                                            <Button size="small" icon={<EditOutlined />} onClick={() => openForm(l)} />
                                        </Tooltip>
                                        <Popconfirm
                                            title={`Xóa ${l.refrigeratorName} - ${l.shelfNumber}?`}
                                            description="Tủ chưa từng có túi sẽ bị xóa; tủ từng có lịch sử sẽ chuyển sang ngừng sử dụng."
                                            okText="Xóa"
                                            cancelText="Hủy"
                                            okButtonProps={{ danger: true }}
                                            disabled={l.currentBagsCount > 0}
                                            onConfirm={() => remove(l)}
                                        >
                                            <Tooltip
                                                title={
                                                    l.currentBagsCount > 0 ? 'Tủ đang có túi máu, không thể xóa' : 'Xóa'
                                                }
                                            >
                                                <Button
                                                    size="small"
                                                    danger
                                                    icon={<DeleteOutlined />}
                                                    disabled={l.currentBagsCount > 0}
                                                    loading={del.isPending && del.variables === l.locationId}
                                                />
                                            </Tooltip>
                                        </Popconfirm>
                                    </Can>
                                </div>
                            ),
                        },
                    ]}
                />
            </SectionCard>

            <SectionCard
                title={`Biên bản sự cố chuỗi lạnh (${incidents.length})`}
                subtitle="Theo dõi các sự cố mất điện, vượt ngưỡng nhiệt độ và tình trạng phong tỏa hàng loạt tủ bảo quản."
            >
                <Table<ColdChainExcursionIncident>
                    size="small"
                    rowKey="incidentId"
                    loading={incidentsQuery.isLoading}
                    dataSource={incidents}
                    pagination={{ pageSize: 6, hideOnSinglePage: true }}
                    locale={{
                        emptyText: (
                            <Empty
                                image={Empty.PRESENTED_IMAGE_SIMPLE}
                                description="Chưa ghi nhận sự cố chuỗi lạnh nào."
                            />
                        ),
                    }}
                    columns={[
                        {
                            title: 'Mã sự cố',
                            dataIndex: 'incidentCode',
                            width: 155,
                            render: (v: string) => <span className="inv-mono" style={{ fontWeight: 700 }}>{v}</span>,
                        },
                        {
                            title: 'Tủ / Ngăn gặp sự cố',
                            key: 'loc',
                            render: (_, r) => (
                                <div>
                                    <b>{r.locationName}</b>
                                    <div style={{ fontSize: 12, color: 'var(--c-text-muted)' }}>
                                        Đo được: <b style={{ color: 'var(--c-danger)' }}>{r.observedTemperature}°C</b> (Chuẩn {r.targetTemperature}°C)
                                    </div>
                                </div>
                            ),
                        },
                        {
                            title: 'Số túi phong tỏa',
                            dataIndex: 'affectedBagsCount',
                            width: 125,
                            align: 'center',
                            render: (n: number) => <StatusPill tone={n > 0 ? 'danger' : 'neutral'} dot={false}>{n} túi</StatusPill>,
                        },
                        {
                            title: 'Nguyên nhân / Khắc phục',
                            key: 'reason',
                            render: (_, r) => (
                                <div style={{ fontSize: 12 }}>
                                    <div>{r.reason}</div>
                                    {r.resolutionNotes && (
                                        <div style={{ color: 'var(--c-success)', marginTop: 2 }}>
                                            Khắc phục: {r.resolutionNotes}
                                        </div>
                                    )}
                                </div>
                            ),
                        },
                        {
                            title: 'Phát hiện / Người báo',
                            key: 'rep',
                            width: 165,
                            render: (_, r) => (
                                <div style={{ fontSize: 12 }}>
                                    <div>{r.reportedByName}</div>
                                    <div style={{ color: 'var(--c-text-muted)' }}>{formatDateTime(r.detectedAt)}</div>
                                </div>
                            ),
                        },
                        {
                            title: 'Trạng thái',
                            dataIndex: 'status',
                            width: 130,
                            render: (st: ColdChainExcursionIncident['status']) => (
                                <StatusPill tone={st === 'OPEN' ? 'danger' : 'success'}>
                                    {st === 'OPEN' ? 'Đang xử lý' : 'Đã khắc phục'}
                                </StatusPill>
                            ),
                        },
                        {
                            title: 'Thao tác',
                            key: 'act',
                            width: 155,
                            align: 'right',
                            render: (_, r) =>
                                r.status === 'OPEN' && can(PERMISSIONS.INVENTORY_APPROVE) ? (
                                    <Button
                                        size="small"
                                        type="primary"
                                        icon={<CheckCircleOutlined />}
                                        onClick={() => {
                                            setResolvingIncident(r)
                                            setPostRepairTemp(r.targetTemperature)
                                            setResolutionNotes('')
                                        }}
                                    >
                                        Xác nhận khắc phục
                                    </Button>
                                ) : (
                                    <span style={{ fontSize: 12, color: 'var(--c-text-muted)' }}>
                                        {r.resolvedByName ? `Đóng: ${r.resolvedByName}` : '—'}
                                    </span>
                                ),
                        },
                    ]}
                />
            </SectionCard>

            <StorageLocationFormModal open={formOpen} location={editing} onClose={() => setFormOpen(false)} />
            <LocationBagsModal location={viewing} onClose={() => setViewing(null)} />
            <LocationTemperatureModal
                location={tempModalLoc}
                canEdit={can(PERMISSIONS.INVENTORY_EDIT)}
                onClose={() => setTempModalLoc(null)}
                onTriggerExcursion={(loc, observedTemp) => setExcursionTarget({ location: loc, observedTemp })}
            />
            <QuarantineExcursionModal
                location={excursionTarget?.location ?? null}
                initialTemperature={excursionTarget?.observedTemp}
                onClose={() => setExcursionTarget(null)}
            />

            <Modal
                open={resolvingIncident !== null}
                title={resolvingIncident ? `Xác nhận khắc phục sự cố ${resolvingIncident.incidentCode}` : ''}
                okText="Cập nhật nhiệt độ & Đóng sự cố"
                cancelText="Hủy"
                width={560}
                style={{ top: 24, paddingBottom: 24 }}
                okButtonProps={{ loading: resolveM.isPending }}
                onCancel={() => setResolvingIncident(null)}
                onOk={() => void handleResolveIncident()}
                destroyOnHidden
            >
                {resolvingIncident && (
                    <div style={{ display: 'grid', gap: 12 }}>
                        <Alert
                            type="info"
                            showIcon
                            title="Các túi máu bị phong tỏa vẫn giữ nguyên trạng thái Tạm khóa"
                            description="Đóng sự cố chỉ xác nhận thiết bị tủ đã ổn định nhiệt độ trở lại. Từng túi máu bị ảnh hưởng cần được thẩm định cảm quan riêng để quét mở khóa tại màn Quét vòng đời túi máu hoặc lập biên bản tiêu hủy."
                        />
                        <div>
                            <label style={{ display: 'block', fontSize: 13, fontWeight: 600, marginBottom: 4 }}>
                                Nhiệt độ đo lại sau khi khắc phục (°C) *
                            </label>
                            <InputNumber
                                style={{ width: '100%' }}
                                min={-80}
                                max={50}
                                step={0.1}
                                precision={1}
                                addonAfter="°C"
                                value={postRepairTemp}
                                onChange={(v) => setPostRepairTemp(typeof v === 'number' ? v : null)}
                            />
                            <div style={{ fontSize: 12, color: 'var(--c-text-muted)', marginTop: 4 }}>
                                Nhiệt độ chuẩn của tủ: <b>{resolvingIncident.targetTemperature}°C</b>. Số đo sẽ được tự động ghi vào Nhật ký nhiệt độ tủ.
                            </div>
                        </div>
                        <div>
                            <label style={{ display: 'block', fontSize: 13, fontWeight: 600, marginBottom: 4 }}>
                                Ghi chú kết quả sửa chữa &amp; khắc phục *
                            </label>
                            <Input.TextArea
                                rows={3}
                                maxLength={500}
                                showCount
                                value={resolutionNotes}
                                onChange={(e) => setResolutionNotes(e.target.value)}
                                placeholder="VD: Đã sửa block làm lạnh, nhiệt độ tủ ổn định lại 4.0°C trong 2 giờ..."
                            />
                        </div>
                    </div>
                )}
            </Modal>
        </div>
    )
}
