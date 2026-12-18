import { useMemo, useState } from 'react'
import { App, Button, DatePicker, Input, Select, Space, Table } from 'antd'
import type { ColumnsType } from 'antd/es/table'
import { DownloadOutlined, EyeOutlined, ReloadOutlined, SearchOutlined } from '@ant-design/icons'
import type { Dayjs } from 'dayjs'
import { parseApiError } from '@/services/apiError'
import { StatusPill } from '@/shared/components'
import { formatDateTime } from '@/shared/formatters/date'
import { auditApi } from '../auditApi'
import { useAuditTableNames, useSystemAuditLogs } from '../hooks'
import type { AuditActionType, AuditLogFilter, AuditLogItem } from '../types'
import AuditDiffModal from './AuditDiffModal'

const { RangePicker } = DatePicker

const ACTION_OPTIONS: Array<{ value: AuditActionType; label: string }> = [
    { value: 'INSERT', label: 'INSERT (Tạo mới)' },
    { value: 'UPDATE', label: 'UPDATE (Cập nhật)' },
    { value: 'STATUS_CHANGE', label: 'STATUS_CHANGE (Đổi trạng thái)' },
    { value: 'DELETE', label: 'DELETE (Xóa)' },
]

function actionTone(action: string): 'success' | 'info' | 'warning' | 'danger' {
    switch (action) {
        case 'INSERT':
            return 'success'
        case 'DELETE':
            return 'danger'
        case 'STATUS_CHANGE':
            return 'warning'
        default:
            return 'info'
    }
}

export default function SystemAuditTab() {
    const { message } = App.useApp()
    const [search, setSearch] = useState('')
    const [tableName, setTableName] = useState<string | undefined>(undefined)
    const [actionType, setActionType] = useState<AuditActionType | undefined>(undefined)
    const [dateRange, setDateRange] = useState<[Dayjs | null, Dayjs | null] | null>(null)
    const [pageNumber, setPageNumber] = useState(1)
    const [pageSize, setPageSize] = useState(20)
    const [exporting, setExporting] = useState(false)
    const [selectedItem, setSelectedItem] = useState<AuditLogItem | null>(null)

    const filter = useMemo<AuditLogFilter>(
        () => ({
            search: search.trim() || undefined,
            tableName,
            actionType,
            fromDate: dateRange?.[0] ? dateRange[0].startOf('day').toISOString() : undefined,
            toDate: dateRange?.[1] ? dateRange[1].endOf('day').toISOString() : undefined,
            pageNumber,
            pageSize,
        }),
        [search, tableName, actionType, dateRange, pageNumber, pageSize],
    )

    const logsQuery = useSystemAuditLogs(filter)
    const tablesQuery = useAuditTableNames()

    const tableOptions = useMemo(
        () => (tablesQuery.data ?? []).map((t) => ({ value: t, label: t })),
        [tablesQuery.data],
    )

    const handleExportCsv = async () => {
        setExporting(true)
        try {
            const blob = await auditApi.exportSystemLogsCsv({
                search: filter.search,
                tableName: filter.tableName,
                actionType: filter.actionType,
                fromDate: filter.fromDate,
                toDate: filter.toDate,
            })
            const url = window.URL.createObjectURL(blob)
            const a = document.createElement('a')
            a.href = url
            a.download = `audit-logs-${new Date().toISOString().slice(0, 10)}.csv`
            document.body.appendChild(a)
            a.click()
            a.remove()
            window.URL.revokeObjectURL(url)
            message.success('Đã xuất tệp CSV nhật ký kiểm toán.')
        } catch (err) {
            message.error(parseApiError(err).message)
        } finally {
            setExporting(false)
        }
    }

    const columns: ColumnsType<AuditLogItem> = useMemo(
        () => [
            {
                title: 'Thời điểm',
                dataIndex: 'createdAt',
                width: 165,
                render: (v: string) => formatDateTime(v),
            },
            {
                title: 'Bảng dữ liệu',
                dataIndex: 'tableName',
                width: 175,
                render: (v: string) => <code style={{ fontWeight: 600 }}>{v}</code>,
            },
            {
                title: 'Hành động',
                dataIndex: 'actionType',
                width: 145,
                render: (v: string) => (
                    <StatusPill tone={actionTone(v)} dot={false}>
                        {v}
                    </StatusPill>
                ),
            },
            {
                title: 'Người thực hiện',
                key: 'actor',
                width: 190,
                render: (_, row) => (
                    <div>
                        <div style={{ fontWeight: 600 }}>
                            {row.performedByName || 'Hệ thống (Worker)'}
                        </div>
                        {row.performedByUsername && (
                            <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                                {row.performedByUsername}
                            </div>
                        )}
                    </div>
                ),
            },
            {
                title: 'Lý do / Mô tả',
                dataIndex: 'changeReason',
                ellipsis: true,
                render: (v?: string | null) => v || '—',
            },
            {
                title: 'IP',
                dataIndex: 'ipAddress',
                width: 120,
                render: (v?: string | null) => (v ? <code>{v}</code> : '—'),
            },
            {
                title: '',
                key: 'actions',
                width: 95,
                align: 'right',
                render: (_, row) => (
                    <Button size="small" icon={<EyeOutlined />} onClick={() => setSelectedItem(row)}>
                        Chi tiết
                    </Button>
                ),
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
                        placeholder="Tìm người thực hiện, bảng, lý do, IP..."
                        prefix={<SearchOutlined style={{ color: 'var(--c-text-subtle)' }} />}
                        value={search}
                        onChange={(e) => {
                            setSearch(e.target.value)
                            setPageNumber(1)
                        }}
                        style={{ width: 260 }}
                    />
                    <Select
                        allowClear
                        showSearch
                        placeholder="Tất cả bảng dữ liệu"
                        options={tableOptions}
                        value={tableName}
                        onChange={(val) => {
                            setTableName(val)
                            setPageNumber(1)
                        }}
                        style={{ width: 210 }}
                    />
                    <Select
                        allowClear
                        placeholder="Tất cả hành động"
                        options={ACTION_OPTIONS}
                        value={actionType}
                        onChange={(val) => {
                            setActionType(val)
                            setPageNumber(1)
                        }}
                        style={{ width: 205 }}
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

                <Space size={8}>
                    <Button
                        icon={<ReloadOutlined spin={logsQuery.isFetching} />}
                        onClick={() => void logsQuery.refetch()}
                    >
                        Làm mới
                    </Button>
                    <Button
                        type="primary"
                        icon={<DownloadOutlined />}
                        loading={exporting}
                        onClick={() => void handleExportCsv()}
                    >
                        Xuất CSV
                    </Button>
                </Space>
            </div>

            <Table<AuditLogItem>
                size="middle"
                rowKey="logId"
                columns={columns}
                dataSource={logsQuery.data?.items ?? []}
                loading={logsQuery.isLoading || logsQuery.isFetching}
                scroll={{ x: 960 }}
                pagination={{
                    current: pageNumber,
                    pageSize,
                    total: logsQuery.data?.totalCount ?? 0,
                    showSizeChanger: true,
                    pageSizeOptions: ['10', '20', '50', '100'],
                    showTotal: (total, range) => `${range[0]}-${range[1]} / ${total} bản ghi`,
                    onChange: (p, ps) => {
                        setPageNumber(p)
                        setPageSize(ps)
                    },
                }}
            />

            <AuditDiffModal item={selectedItem} onClose={() => setSelectedItem(null)} />
        </div>
    )
}
