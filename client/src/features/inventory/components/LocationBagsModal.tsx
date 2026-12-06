import { useEffect, useState } from 'react'
import { Alert, Input, Modal, Space, Table, Tag } from 'antd'
import { SearchOutlined, WarningOutlined } from '@ant-design/icons'
import { StatusPill } from '@/shared/components'
import { useBags } from '../stockHooks'
import { fmtDay, isBagMisplacedZone, storageZoneMeta } from '../stockFormat'
import type { BloodBag } from '../stockTypes'
import type { StorageLocation } from '../types'
import { BagStatusTag, BloodGroupTag } from './StockBadges'

interface Props {
    location: StorageLocation | null
    onClose: () => void
}

const DEFAULT_PAGE_SIZE = 10

/** Chi tiết các túi máu đang lưu trong 1 tủ: GET /api/blood-bags?locationId= */
export default function LocationBagsModal({ location, onClose }: Props) {
    const [keyword, setKeyword] = useState('')
    const [search, setSearch] = useState('')
    const [page, setPage] = useState(1)
    const [pageSize, setPageSize] = useState(DEFAULT_PAGE_SIZE)

    useEffect(() => {
        const t = setTimeout(() => { setSearch(keyword.trim()); setPage(1) }, 400)
        return () => clearTimeout(t)
    }, [keyword])

    const { data, isLoading, isFetching } = useBags(
        { locationId: location?.locationId, search: search || undefined, pageNumber: page, pageSize },
        location !== null,
    )

    const close = () => { setKeyword(''); setSearch(''); setPage(1); onClose() }
    const items = data?.items ?? []
    const misplacedCount = items.filter((b) => isBagMisplacedZone(b)).length
    const zoneMeta = location ? storageZoneMeta(location.zone) : null

    return (
        <Modal
            open={location !== null}
            onCancel={close}
            footer={null}
            width={920}
            destroyOnHidden
            title={
                location ? (
                    <Space size={8} wrap>
                        <span>
                            Túi máu trong {location.refrigeratorName} - {location.shelfNumber} ({location.targetTemperature}°C)
                        </span>
                        {zoneMeta && <StatusPill tone={zoneMeta.tone} dot={false}>{zoneMeta.label}</StatusPill>}
                    </Space>
                ) : ''
            }
        >
            {misplacedCount > 0 && (
                <Alert
                    type="warning"
                    showIcon
                    icon={<WarningOutlined />}
                    style={{ marginBottom: 12 }}
                    title={`Có ${misplacedCount} túi máu đang nằm lệch phân vùng trong ngăn tủ này`}
                    description="Các túi đã tạm khóa (LOCKED) cần được điều chuyển vật lý sang tủ Cách ly chờ hủy (Biohazard)."
                />
            )}
            <div className="disp-tools">
                <Input
                    style={{ maxWidth: 280 }}
                    prefix={<SearchOutlined />}
                    placeholder="Tìm mã túi máu..."
                    value={keyword}
                    onChange={(e) => setKeyword(e.target.value)}
                    allowClear
                />
            </div>
            <Table<BloodBag>
                size="small"
                rowKey="bagId"
                loading={isLoading || isFetching}
                dataSource={items}
                scroll={{ x: 760 }}
                locale={{ emptyText: 'Tủ này đang trống' }}
                pagination={{
                    current: page,
                    pageSize,
                    total: data?.totalCount ?? 0,
                    showSizeChanger: true,
                    pageSizeOptions: ['10', '20', '50', '100'],
                    showTotal: (t, [a, b]) => `Hiển thị ${a}–${b} / ${t} túi máu`,
                    onChange: (p, ps) => {
                        setPage(ps !== pageSize ? 1 : p)
                        setPageSize(ps)
                    },
                }}
                columns={[
                    { title: 'Mã túi máu', dataIndex: 'barcode', render: (v: string) => <span className="inv-mono">{v}</span> },
                    { title: 'Nhóm máu', dataIndex: 'bloodGroup', width: 90, render: (v: string) => <BloodGroupTag value={v} /> },
                    { title: 'Sản phẩm', dataIndex: 'componentTypeName' },
                    { title: 'Thể tích', dataIndex: 'volumeMl', width: 90, render: (v: number) => `${v} ml` },
                    { title: 'Hết hạn', dataIndex: 'expiredAt', width: 110, render: fmtDay },
                    {
                        title: 'Trạng thái', dataIndex: 'status', width: 220,
                        render: (v: string, r) => (
                            <Space size={4} wrap>
                                <BagStatusTag status={v} />
                                {isBagMisplacedZone(r) && (
                                    <Tag color="error" icon={<WarningOutlined />}>
                                        {v === 'LOCKED' ? 'Cần chuyển sang tủ Chờ hủy' : 'Lệch phân vùng'}
                                    </Tag>
                                )}
                            </Space>
                        ),
                    },
                ]}
            />
        </Modal>
    )
}