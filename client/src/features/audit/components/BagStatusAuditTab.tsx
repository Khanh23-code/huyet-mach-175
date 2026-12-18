import { useMemo, useState } from 'react'
import { Button, DatePicker, Input, Select, Space, Table } from 'antd'
import type { ColumnsType } from 'antd/es/table'
import { ReloadOutlined, SearchOutlined } from '@ant-design/icons'
import type { Dayjs } from 'dayjs'
import { BagStatusTag } from '@/features/inventory/components/StockBadges'
import { statusMeta } from '@/features/inventory/stockFormat'
import { BloodGroupTag } from '@/shared/components'
import { formatDateTime } from '@/shared/formatters/date'
import { useBagStatusAuditLogs } from '../hooks'
import type { BagStatusAuditFilter, BagStatusAuditItem } from '../types'

const { RangePicker } = DatePicker

const BAG_STATUS_OPTIONS = [
    'NEWLY_COLLECTED',
    'READY_TESTING',
    'TESTED_PASSED',
    'PROCESSED',
    'AVAILABLE',
    'RESERVED',
    'ISSUED',
    'TRANSFUSED',
    'LOCKED',
    'DISCARDED',
].map((s) => ({ value: s, label: `${statusMeta(s).label} (${s})` }))

export default function BagStatusAuditTab() {
    const [search, setSearch] = useState('')
    const [toStatus, setToStatus] = useState<string | undefined>(undefined)
    const [dateRange, setDateRange] = useState<[Dayjs | null, Dayjs | null] | null>(null)
    const [pageNumber, setPageNumber] = useState(1)
    const [pageSize, setPageSize] = useState(20)

    const filter = useMemo<BagStatusAuditFilter>(
        () => ({
            search: search.trim() || undefined,
            toStatus,
            fromDate: dateRange?.[0] ? dateRange[0].startOf('day').toISOString() : undefined,
            toDate: dateRange?.[1] ? dateRange[1].endOf('day').toISOString() : undefined,
            pageNumber,
            pageSize,
        }),
        [search, toStatus, dateRange, pageNumber, pageSize],
    )

    const query = useBagStatusAuditLogs(filter)

    const columns: ColumnsType<BagStatusAuditItem> = useMemo(
        () => [
            {
                title: 'Thời điểm',
                dataIndex: 'createdAt',
                width: 165,
                render: (v: string) => formatDateTime(v),
            },
            {
                title: 'Mã túi máu',
                dataIndex: 'barcode',
                width: 180,
                render: (v: string) => <code style={{ fontWeight: 700 }}>{v || '—'}</code>,
            },
            {
                title: 'Nhóm máu',
                dataIndex: 'bloodGroup',
                width: 90,
                align: 'center',
                render: (g: string) => (g ? <BloodGroupTag value={g} size="sm" /> : '—'),
            },
            {
                title: 'Chuyển trạng thái',
                key: 'transition',
                width: 280,
                render: (_, row) => (
                    <Space size={6} wrap>
                        <BagStatusTag status={row.fromStatus} label={statusMeta(row.fromStatus).label} />
                        <span>-&gt;</span>
                        <BagStatusTag status={row.toStatus} label={statusMeta(row.toStatus).label} />
                    </Space>
                ),
            },
            {
                title: 'Người thực hiện',
                dataIndex: 'performedByName',
                width: 170,
                render: (v?: string | null) => v || 'Hệ thống (Worker)',
            },
            {
                title: 'Nhiệt độ',
                dataIndex: 'temperature',
                width: 95,
                align: 'center',
                render: (t?: number | null) => (t !== null && t !== undefined ? `${t}°C` : '—'),
            },
            {
                title: 'Ghi chú',
                dataIndex: 'notes',
                ellipsis: true,
                render: (v?: string | null, row?: BagStatusAuditItem) => {
                    const parts: string[] = []
                    if (row?.reasonCode) parts.push(`[${row.reasonCode}]`)
                    if (v) parts.push(v)
                    return parts.length > 0 ? parts.join(' - ') : '—'
                },
            },
        ],
        [],
    )

    return (
        <div style={{ display: 'grid', gap: 14 }}>
            <div style={{ display: 'flex', justifyContent: 'space-between', flexWrap: 'wrap', gap: 10 }}>
                <Space wrap size={8}>
                    <Input
                        allowClear
                        placeholder="Tìm theo mã túi, người thực hiện, ghi chú..."
                        prefix={<SearchOutlined style={{ color: 'var(--c-text-subtle)' }} />}
                        value={search}
                        onChange={(e) => {
                            setSearch(e.target.value)
                            setPageNumber(1)
                        }}
                        style={{ width: 280 }}
                    />
                    <Select
                        allowClear
                        showSearch
                        optionFilterProp="label"
                        placeholder="Trạng thái đích"
                        options={BAG_STATUS_OPTIONS}
                        value={toStatus}
                        onChange={(val) => {
                            setToStatus(val)
                            setPageNumber(1)
                        }}
                        style={{ width: 230 }}
                    />
                    <RangePicker
                        format="DD/MM/YYYY"
                        placeholder={['Từ ngày', 'Đến ngày']}
                        value={dateRange}
                        onChange={(vals) => {
                            setDateRange(vals)
                            setPageNumber(1)
                        }}
                    />
                </Space>

                <Button
                    icon={<ReloadOutlined spin={query.isFetching} />}
                    onClick={() => void query.refetch()}
                >
                    Làm mới
                </Button>
            </div>

            <Table<BagStatusAuditItem>
                size="middle"
                rowKey="logId"
                columns={columns}
                dataSource={query.data?.items ?? []}
                loading={query.isLoading || query.isFetching}
                scroll={{ x: 960 }}
                pagination={{
                    current: pageNumber,
                    pageSize,
                    total: query.data?.totalCount ?? 0,
                    showSizeChanger: true,
                    pageSizeOptions: ['10', '20', '50', '100'],
                    showTotal: (total, range) => `${range[0]}-${range[1]} / ${total} bản ghi`,
                    onChange: (p, ps) => {
                        setPageNumber(p)
                        setPageSize(ps)
                    },
                }}
            />
        </div>
    )
}
