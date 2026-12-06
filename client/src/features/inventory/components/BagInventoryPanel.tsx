import { useEffect, useState } from 'react'
import { Alert, Button, Checkbox, Input, Radio, Select, Space, Table, Tag } from 'antd'
import { BarcodeOutlined, SearchOutlined, SwapOutlined, WarningOutlined } from '@ant-design/icons'
import Can from '@/features/auth/components/Can'
import { PERMISSIONS } from '@/config/permissions'
import { SectionCard } from '@/shared/components'
import { useBags } from '../stockHooks'
import {
    BLOOD_GROUPS, STATUS_FILTER_OPTIONS, bloodGroupParams, fmtDay, isBagMisplacedZone, storageZoneMeta,
} from '../stockFormat'
import type { BloodBag, RelocatableBag } from '../stockTypes'
import { BagStatusTag, BloodGroupTag } from './StockBadges'
import RelocateBagModal from './RelocateBagModal'

const DEFAULT_PAGE_SIZE = 20
const NO_MOVE = ['DISCARDED', 'TRANSFUSED', 'ISSUED', 'PROCESSED']
const NEAR_EXPIRY_HOURS = 72

export default function BagInventoryPanel() {
    const [group, setGroup] = useState('ALL')
    const [status, setStatus] = useState<string | undefined>()
    const [keyword, setKeyword] = useState('')
    const [search, setSearch] = useState('')
    const [misplacedOnly, setMisplacedOnly] = useState(false)
    const [page, setPage] = useState(1)
    const [pageSize, setPageSize] = useState(DEFAULT_PAGE_SIZE)
    const [moving, setMoving] = useState<RelocatableBag | null>(null)

    useEffect(() => {
        const t = setTimeout(() => { setSearch(keyword.trim()); setPage(1) }, 400)
        return () => clearTimeout(t)
    }, [keyword])

    const { data, isLoading, isFetching } = useBags({
        ...bloodGroupParams(group),
        status,
        search: search || undefined,
        requiresZoneRelocation: misplacedOnly ? true : undefined,
        pageNumber: page,
        pageSize,
    })

    const nearExpiry = (iso: string) => new Date(iso).getTime() - Date.now() < NEAR_EXPIRY_HOURS * 3_600_000
    const rows = data?.items ?? []
    const misplacedCount = rows.filter((r) => isBagMisplacedZone(r)).length

    return (
        <SectionCard>
            <div className="stk-toolbar">
                <Radio.Group
                    optionType="button"
                    buttonStyle="solid"
                    value={group}
                    onChange={(e) => { setGroup(e.target.value); setPage(1) }}
                    options={[{ value: 'ALL', label: 'Tất cả' }, ...BLOOD_GROUPS.map((g) => ({ value: g, label: g }))]}
                />
                <div className="disp-tools" style={{ marginBottom: 0 }}>
                    <Select
                        style={{ width: 160 }} allowClear placeholder="Mọi trạng thái"
                        value={status} onChange={(v) => { setStatus(v); setPage(1) }} options={STATUS_FILTER_OPTIONS}
                    />
                    <Input
                        style={{ width: 240 }} prefix={<SearchOutlined />} placeholder="Tìm mã túi máu..."
                        value={keyword} onChange={(e) => setKeyword(e.target.value)} allowClear
                    />
                    <Checkbox
                        checked={misplacedOnly}
                        onChange={(e) => { setMisplacedOnly(e.target.checked); setPage(1) }}
                    >
                        Chỉ túi lệch phân khu
                    </Checkbox>
                </div>
            </div>

            {misplacedCount > 0 && !misplacedOnly && (
                <Alert
                    type="warning"
                    showIcon
                    icon={<WarningOutlined />}
                    style={{ marginBottom: 12 }}
                    title={`Có ${misplacedCount} túi máu đang nằm lệch phân vùng trên trang hiện tại`}
                    description="Các túi đã khóa (LOCKED) cần được bấm 'Đổi vị trí' để chuyển sang tủ Cách ly chờ hủy (Biohazard)."
                    action={
                        <Button size="small" onClick={() => { setMisplacedOnly(true); setPage(1) }}>
                            Lọc toàn kho
                        </Button>
                    }
                />
            )}

            <Table<BloodBag>
                size="middle"
                rowKey="bagId"
                loading={isLoading || isFetching}
                dataSource={rows}
                scroll={{ x: 1080 }}
                locale={{ emptyText: 'Không có túi máu phù hợp' }}
                pagination={{
                    current: page,
                    pageSize,
                    total: data?.totalCount ?? 0,
                    showSizeChanger: true,
                    pageSizeOptions: ['10', '20', '50', '100'],
                    onChange: (p, ps) => {
                        setPage(ps !== pageSize ? 1 : p)
                        setPageSize(ps)
                    },
                    showTotal: (t, [a, b]) => `Hiển thị ${a}–${b} / ${t} túi máu`,
                }}
                columns={[
                    { title: 'Mã túi máu', dataIndex: 'barcode', render: (v: string) => <span className="inv-mono"><BarcodeOutlined /> <b>{v}</b></span> },
                    { title: 'Nhóm máu', dataIndex: 'bloodGroup', width: 100, render: (v: string) => <BloodGroupTag value={v} /> },
                    { title: 'Sản phẩm', dataIndex: 'componentTypeName' },
                    { title: 'Thể tích', dataIndex: 'volumeMl', width: 90, render: (v: number) => `${v} ml` },
                    { title: 'Ngày thu', dataIndex: 'collectedAt', width: 110, render: fmtDay },
                    {
                        title: 'Hết hạn', dataIndex: 'expiredAt', width: 110,
                        render: (v: string, r) => (
                            <span style={nearExpiry(v) && !NO_MOVE.includes(r.status) ? { color: 'var(--c-danger)', fontWeight: 600 } : undefined}>
                                {fmtDay(v)}
                            </span>
                        ),
                    },
                    {
                        title: 'Vị trí', dataIndex: 'storageLocationName', width: 170,
                        render: (v: string | null | undefined, r) => (
                            <div>
                                <div>{v || '—'}</div>
                                {r.locationZone && (
                                    <div className="stk-muted" style={{ fontSize: 12 }}>
                                        {storageZoneMeta(r.locationZone).shortLabel}
                                    </div>
                                )}
                            </div>
                        ),
                    },
                    {
                        title: 'Trạng thái', dataIndex: 'status', width: 210,
                        render: (v: string, r) => (
                            <Space size={4} wrap>
                                <BagStatusTag status={v} />
                                {isBagMisplacedZone(r) && (
                                    <Tag color="error" icon={<WarningOutlined />}>
                                        {v === 'LOCKED' ? 'Chưa chuyển tủ Chờ hủy' : 'Lệch phân vùng'}
                                    </Tag>
                                )}
                            </Space>
                        ),
                    },
                    {
                        title: '', width: 130, align: 'right',
                        render: (_: unknown, r) => (
                            <Can do={PERMISSIONS.INVENTORY_EDIT}>
                                <Button
                                    size="small"
                                    danger={isBagMisplacedZone(r)}
                                    icon={<SwapOutlined />}
                                    disabled={NO_MOVE.includes(r.status)}
                                    onClick={() => setMoving(r)}
                                >
                                    {isBagMisplacedZone(r) && r.status === 'LOCKED' ? 'Chuyển chờ hủy' : 'Đổi vị trí'}
                                </Button>
                            </Can>
                        ),
                    },
                ]}
            />
            <RelocateBagModal bag={moving} onClose={() => setMoving(null)} />
        </SectionCard>
    )
}