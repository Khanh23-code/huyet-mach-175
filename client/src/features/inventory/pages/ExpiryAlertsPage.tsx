import { useEffect, useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import dayjs from 'dayjs'
import { Alert, App, Button, Input, Select, Skeleton, Space, Table, Tag } from 'antd'
import {
    BellOutlined, DownloadOutlined, ExclamationOutlined, HourglassOutlined, ReloadOutlined, SearchOutlined,
    SwapOutlined, WarningOutlined,
} from '@ant-design/icons'
import { usePermission } from '@/features/auth/usePermission'
import { PERMISSIONS } from '@/config/permissions'
import { parseApiError } from '@/services/apiError'
import { BloodGroupTag, PageContainer, PageHeader, SectionCard, StatusPill, type StatusPillTone } from '@/shared/components'
import { COMPONENT_LABEL } from '../format'
import { useExpiringSoon, useTransitionBag } from '../stockHooks'
import { fmtRemaining, isBagMisplacedZone, storageZoneMeta } from '../stockFormat'
import type { ExpiringSoonBag, RelocatableBag } from '../stockTypes'
import RelocateBagModal from '../components/RelocateBagModal'
import './InventoryPages.css'
import './Disposal.css'
import './Stock.css'
import './ExpiryAlerts.css'

const REFRESH_MS = 30_000
const DEFAULT_PAGE_SIZE = 20
const DAY_OPTIONS = [1, 3, 7, 14, 30].map((d) => ({ value: d, label: `${d} ngày` }))
const COMPONENT_OPTIONS = Object.entries(COMPONENT_LABEL).map(([value, label]) => ({ value, label }))
const two = (n: number) => String(n).padStart(2, '0')

const expiryTone = (h: number): StatusPillTone => (h < 24 ? 'danger' : h <= 72 ? 'warning' : 'info')

export default function ExpiryAlertsPage() {
    const { message, modal } = App.useApp()
    const navigate = useNavigate()
    const { can } = usePermission()
    const lock = useTransitionBag()

    const [days, setDays] = useState(7)
    const [component, setComponent] = useState<string | undefined>()
    const [keyword, setKeyword] = useState('')
    const [search, setSearch] = useState('')
    const [page, setPage] = useState(1)
    const [pageSize, setPageSize] = useState(DEFAULT_PAGE_SIZE)
    const [moving, setMoving] = useState<RelocatableBag | null>(null)

    useEffect(() => {
        const t = setTimeout(() => {
            setSearch(keyword.trim())
            setPage(1)
        }, 350)
        return () => clearTimeout(t)
    }, [keyword])

    const { data, isLoading, isFetching, refetch, dataUpdatedAt } = useExpiringSoon(
        {
            daysThreshold: days,
            componentType: component,
            search: search || undefined,
            pageNumber: page,
            pageSize,
        },
        REFRESH_MS,
    )
    const { data: under24Data, isLoading: under24Loading } = useExpiringSoon(
        { daysThreshold: 1, pageNumber: 1, pageSize: 1 },
        REFRESH_MS,
    )
    const { data: under72Data, isLoading: under72Loading } = useExpiringSoon(
        { daysThreshold: 3, pageNumber: 1, pageSize: 1 },
        REFRESH_MS,
    )

    // Backend đã sắp xếp tăng dần theo ExpiredAt (FEFO)
    const rows = useMemo(() => data?.items ?? [], [data])
    const totalCount = data?.totalCount ?? 0

    const under24 = under24Data?.totalCount ?? 0
    const d1to3 = Math.max(0, (under72Data?.totalCount ?? 0) - under24)
    const misplacedCount = rows.filter((r) => isBagMisplacedZone(r)).length

    const canDispose = (r: ExpiringSoonBag) =>
        can(PERMISSIONS.DISPOSAL_EDIT) && (r.status === 'LOCKED' || can(PERMISSIONS.INVENTORY_EDIT))

    const dispose = (r: ExpiringSoonBag) =>
        modal.confirm({
            title: 'Lập biên bản hủy',
            content:
                r.status === 'LOCKED'
                    ? `Chuyển sang trang lập biên bản hủy cho túi ${r.barcode}?`
                    : `Túi ${r.barcode} sẽ được tạm khóa rồi chuyển sang trang lập biên bản hủy. Tiếp tục?`,
            okText: 'Tiếp tục',
            cancelText: 'Hủy',
            onOk: async () => {
                try {
                    if (r.status !== 'LOCKED') {
                        await lock.mutateAsync({ barcode: r.barcode, targetStatus: 'LOCKED', notes: 'Cận hạn - đề xuất hủy' })
                    }
                    navigate(`/inventory/disposals?barcode=${encodeURIComponent(r.barcode)}`)
                } catch (e) {
                    message.error(parseApiError(e).message)
                    throw e // giữ hộp thoại mở
                }
            },
        })

    /** Xuất CSV (BOM để Excel đọc đúng tiếng Việt). */
    const exportCsv = () => {
        const head = ['Mã túi máu', 'Nhóm máu', 'Loại chế phẩm', 'Hạn sử dụng', 'Thời gian còn lại', 'Vị trí', 'Phân vùng']
        const esc = (v: string) => `"${v.replace(/"/g, '""')}"`
        const lines = rows.map((r) =>
            [
                r.barcode,
                r.bloodGroup,
                r.componentTypeName,
                dayjs(r.expiredAt).format('DD/MM/YYYY HH:mm'),
                fmtRemaining(r.hoursRemaining),
                r.storageLocationName ?? '',
                r.locationZone ? storageZoneMeta(r.locationZone).label : '',
            ]
                .map(esc).join(','),
        )
        const blob = new Blob(['\uFEFF' + [head.map(esc).join(','), ...lines].join('\n')], { type: 'text/csv;charset=utf-8' })
        const a = document.createElement('a')
        a.href = URL.createObjectURL(blob)
        a.download = `tui-mau-can-han-${dayjs().format('YYYYMMDD-HHmm')}.csv`
        a.click()
        URL.revokeObjectURL(a.href)
    }

    return (
        <PageContainer>
            <PageHeader
                breadcrumb={[{ title: 'Túi máu & Kho' }, { title: 'Cảnh báo cận hạn' }]}
                title="Cảnh báo túi máu cận hạn"
                subtitle="Danh sách được tự động sắp xếp theo mức độ khẩn cấp và thời gian còn lại."
                extra={
                    <Button size="large" icon={<DownloadOutlined />} disabled={rows.length === 0} onClick={exportCsv}>
                        Xuất danh sách
                    </Button>
                }
            />

            <div className="exp-top">
                <div className="exp-stat">
                    <span className="exp-stat__icon exp-stat__icon--red"><ExclamationOutlined /></span>
                    <div><b>{under24Loading ? '—' : two(under24)}</b><small>Dưới 24 giờ</small></div>
                </div>
                <div className="exp-stat">
                    <span className="exp-stat__icon exp-stat__icon--amber"><HourglassOutlined /></span>
                    <div><b>{under24Loading || under72Loading ? '—' : two(d1to3)}</b><small>Từ 1–3 ngày</small></div>
                </div>
                <div className="exp-threshold">
                    <BellOutlined className="exp-threshold__bell" />
                    <div>
                        <b>Ngưỡng cảnh báo đang áp dụng: {days} ngày</b>
                        <small>Ưu tiên phân bổ theo nguyên tắc FEFO</small>
                    </div>
                    <Select
                        className="exp-threshold__select"
                        value={days}
                        options={DAY_OPTIONS}
                        onChange={(v) => { setDays(v); setPage(1) }}
                        aria-label="Hết hạn trong bao nhiêu ngày"
                    />
                </div>
            </div>

            {misplacedCount > 0 && (
                <Alert
                    type="warning"
                    showIcon
                    icon={<WarningOutlined />}
                    style={{ marginBottom: 16 }}
                    title={`Có ${misplacedCount} túi đã khóa (LOCKED) nhưng chưa chuyển sang tủ Cách ly chờ hủy (Biohazard)`}
                    description="Vui lòng bấm 'Chuyển tủ Chờ hủy' để điều chuyển vật lý khỏi tủ Biệt trữ hoặc Kho an toàn."
                />
            )}

            <SectionCard
                title="Danh sách cần xử lý"
                subtitle={`${two(totalCount)} túi máu đang cận hạn sử dụng`}
                noPadding
                extra={
                    <div className="disp-tools" style={{ marginBottom: 0 }}>
                        <Input
                            style={{ width: 240 }} size="large" prefix={<SearchOutlined />} placeholder="Tìm mã túi máu..."
                            value={keyword} allowClear onChange={(e) => { setKeyword(e.target.value); setPage(1) }}
                        />
                        <Select
                            size="large" style={{ width: 200 }} allowClear placeholder="Tất cả chế phẩm"
                            options={COMPONENT_OPTIONS} value={component} onChange={(v) => { setComponent(v); setPage(1) }}
                        />
                    </div>
                }
            >
                {isLoading ? (
                    <div style={{ padding: 'var(--space-6)' }}><Skeleton active paragraph={{ rows: 5 }} /></div>
                ) : (
                    <Table<ExpiringSoonBag>
                        rowKey="bagId"
                        loading={isFetching && !isLoading}
                        dataSource={rows}
                        scroll={{ x: 1180 }}
                        locale={{ emptyText: `Không có túi máu nào hết hạn trong ${days} ngày tới` }}
                        rowClassName={(r) => (r.hoursRemaining < 24 ? 'exp-row-urgent' : '')}
                        pagination={{
                            current: page,
                            pageSize,
                            total: totalCount,
                            showSizeChanger: true,
                            pageSizeOptions: ['10', '20', '50', '100'],
                            showTotal: (t, [a, b]) => `Hiển thị ${a}–${b} / ${t} túi máu`,
                            onChange: (p, ps) => {
                                setPage(ps !== pageSize ? 1 : p)
                                setPageSize(ps)
                            },
                        }}
                        columns={[
                            {
                                title: 'MÃ TÚI MÁU', dataIndex: 'barcode',
                                render: (v: string) => <span className="exp-code"><i className="exp-drop" />{v}</span>,
                            },
                            { title: 'NHÓM MÁU', dataIndex: 'bloodGroup', width: 120, render: (v: string) => <BloodGroupTag value={v} /> },
                            { title: 'LOẠI CHẾ PHẨM', dataIndex: 'componentTypeName' },
                            {
                                title: 'VỊ TRÍ', dataIndex: 'storageLocationName', width: 210,
                                render: (v: string | null | undefined, r) => (
                                    <Space direction="vertical" size={2}>
                                        <span>{v || '—'}</span>
                                        {r.locationZone && (
                                            <Space size={4} wrap>
                                                <StatusPill tone={storageZoneMeta(r.locationZone).tone} dot={false}>
                                                    {storageZoneMeta(r.locationZone).shortLabel}
                                                </StatusPill>
                                                {isBagMisplacedZone(r) && (
                                                    <Tag color="error" icon={<WarningOutlined />}>
                                                        {r.status === 'LOCKED' ? 'Chưa chuyển chờ hủy' : 'Lệch phân vùng'}
                                                    </Tag>
                                                )}
                                            </Space>
                                        )}
                                    </Space>
                                ),
                            },
                            {
                                title: 'HẠN SỬ DỤNG', dataIndex: 'expiredAt', width: 180,
                                render: (v: string) => dayjs(v).format('DD/MM/YYYY - HH:mm'),
                            },
                            {
                                title: 'THỜI GIAN CÒN LẠI', dataIndex: 'hoursRemaining', width: 170,
                                render: (h: number) => <StatusPill tone={expiryTone(h)}>{fmtRemaining(h)}</StatusPill>,
                            },
                            {
                                title: 'THAO TÁC', width: 340,
                                render: (_: unknown, r) => (
                                    <div className="inv-actions" style={{ flexWrap: 'wrap' }}>
                                        {isBagMisplacedZone(r) && can(PERMISSIONS.INVENTORY_EDIT) && (
                                            <Button
                                                danger
                                                icon={<SwapOutlined />}
                                                onClick={() => setMoving(r)}
                                            >
                                                Chuyển tủ Chờ hủy
                                            </Button>
                                        )}
                                        {r.status === 'AVAILABLE' && can(PERMISSIONS.BLOOD_REQUEST_APPROVE) && (
                                            <Button
                                                color="primary"
                                                variant="filled"
                                                onClick={() => navigate('/coordination/queue')}
                                            >
                                                Ưu tiên phân bổ
                                            </Button>
                                        )}
                                        {canDispose(r) && (
                                            <Button danger loading={lock.isPending && lock.variables?.barcode === r.barcode} onClick={() => dispose(r)}>
                                                Lập biên bản hủy
                                            </Button>
                                        )}
                                    </div>
                                ),
                            },
                        ]}
                    />
                )}

                <div className="exp-foot">
                    <span>Cập nhật lần cuối lúc {dataUpdatedAt ? dayjs(dataUpdatedAt).format('HH:mm - DD/MM/YYYY') : '—'}</span>
                    <span className="exp-foot__live">
                        <i /> Dữ liệu thời gian thực
                        <Button type="link" size="small" icon={<ReloadOutlined />} loading={isFetching} onClick={() => refetch()}>Làm mới</Button>
                    </span>
                </div>
            </SectionCard>
            <RelocateBagModal bag={moving} onClose={() => setMoving(null)} />
        </PageContainer>
    )
}