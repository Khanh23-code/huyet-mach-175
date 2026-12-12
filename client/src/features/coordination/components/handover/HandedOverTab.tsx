import { useCallback, useMemo } from 'react'
import { Alert, Button, Empty, Input, Select, Table, Tooltip } from 'antd'
import type { ColumnsType } from 'antd/es/table'
import { CopyOutlined, EyeOutlined, RightOutlined, SearchOutlined } from '@ant-design/icons'
import { BagStatusTag } from '@/features/inventory/components/StockBadges'
import { BloodGroupTag, StatusPill } from '@/shared/components'
import { formatDateTime } from '@/shared/formatters/date'
import type { IssuedHandoverBagDto } from '../../types'
import {
    BLOOD_GROUP_OPTIONS,
    COMPONENT_OPTIONS,
    HANDED_OVER_STATUS_OPTIONS,
} from './handoverConstants'
import { useExpandableRows } from './useExpandableRows'

interface HandedOverRequestGroup {
    requestId: string
    requestCode: string
    patientCode: string
    patientName: string
    departmentName?: string | null
    bags: IssuedHandoverBagDto[]
    latestIssuedAt?: string | null
    latestIssuedByName?: string | null
    latestReceivedByName?: string | null
    bloodGroups: string[]
    status: string
}

interface HandedOverTabProps {
    canApprove: boolean
    loading: boolean
    items: IssuedHandoverBagDto[]
    totalCount: number
    page: number
    search: string
    status: 'ISSUED' | 'TRANSFUSED'
    bloodGroup: string
    component: string
    onSearchChange: (val: string) => void
    onStatusChange: (val: 'ISSUED' | 'TRANSFUSED') => void
    onBloodGroupChange: (val: string) => void
    onComponentChange: (val: string) => void
    onPageChange: (page: number) => void
    onCopyBarcode: (barcode: string) => void
    onOpenDetailDrawer: (bag: IssuedHandoverBagDto) => void
}

export default function HandedOverTab({
    canApprove,
    loading,
    items,
    totalCount,
    page,
    search,
    status,
    bloodGroup,
    component,
    onSearchChange,
    onStatusChange,
    onBloodGroupChange,
    onComponentChange,
    onPageChange,
    onCopyBarcode,
    onOpenDetailDrawer,
}: HandedOverTabProps) {
    const { mountedExpandedKeys, openExpandedKeys, toggleRow } = useExpandableRows()

    const groupedRequests = useMemo<HandedOverRequestGroup[]>(() => {
        const map = new Map<string, HandedOverRequestGroup>()
        for (const bag of items) {
            const existing = map.get(bag.requestId)
            if (existing) {
                existing.bags.push(bag)
                if (!existing.bloodGroups.includes(bag.bloodGroup)) {
                    existing.bloodGroups.push(bag.bloodGroup)
                }
                if (
                    bag.issuedAt &&
                    (!existing.latestIssuedAt ||
                        new Date(bag.issuedAt).getTime() > new Date(existing.latestIssuedAt).getTime())
                ) {
                    existing.latestIssuedAt = bag.issuedAt
                    existing.latestIssuedByName = bag.issuedByName
                    existing.latestReceivedByName = bag.receivedByName
                }
            } else {
                map.set(bag.requestId, {
                    requestId: bag.requestId,
                    requestCode: bag.requestCode,
                    patientCode: bag.patientCode,
                    patientName: bag.patientName,
                    departmentName: bag.departmentName,
                    bags: [bag],
                    latestIssuedAt: bag.issuedAt,
                    latestIssuedByName: bag.issuedByName,
                    latestReceivedByName: bag.receivedByName,
                    bloodGroups: [bag.bloodGroup],
                    status: bag.status,
                })
            }
        }
        return Array.from(map.values())
    }, [items])

    const requestColumns: ColumnsType<HandedOverRequestGroup> = useMemo(
        () => [
            {
                title: 'ĐƠN YÊU CẦU',
                key: 'requestCode',
                width: 190,
                render: (_, group) => (
                    <StatusPill tone="info" dot={false}>
                        {group.requestCode}
                    </StatusPill>
                ),
            },
            {
                title: 'NGƯỜI BỆNH / KHOA',
                key: 'patient',
                render: (_, group) => (
                    <div style={{ display: 'grid', gap: 2 }}>
                        <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
                            <strong style={{ color: 'var(--c-text)' }}>{group.patientName}</strong>
                            <span className="text-mono" style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                                ({group.patientCode})
                            </span>
                        </div>
                        <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
                            {group.bloodGroups.map((bg) => (
                                <BloodGroupTag key={bg} value={bg} size="sm" />
                            ))}
                            {group.departmentName && (
                                <span style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                                    {group.departmentName}
                                </span>
                            )}
                        </div>
                    </div>
                ),
            },
            {
                title: 'SỐ TÚI ĐÃ BÀN GIAO',
                key: 'bagCount',
                width: 180,
                render: (_, group) => (
                    <StatusPill tone="purple" dot={false}>
                        {group.bags.length} túi máu
                    </StatusPill>
                ),
            },
            {
                title: 'NGƯỜI & GIỜ BÀN GIAO',
                key: 'handoverMeta',
                render: (_, group) => {
                    if (!group.latestIssuedByName && !group.latestIssuedAt) {
                        return <span style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-subtle)' }}>—</span>
                    }
                    return (
                        <div>
                            <div style={{ fontSize: 'var(--text-sm)', fontWeight: 600, color: 'var(--c-text)' }}>
                                {group.latestIssuedByName || 'KTV BBNK'}
                            </div>
                            <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                                {group.latestIssuedAt ? formatDateTime(group.latestIssuedAt) : '—'}
                            </div>
                            {group.latestReceivedByName && (
                                <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-secondary)' }}>
                                    Nhận: {group.latestReceivedByName}
                                </div>
                            )}
                        </div>
                    )
                },
            },
            {
                title: 'TRẠNG THÁI',
                key: 'status',
                align: 'center',
                width: 140,
                render: (_, group) => <BagStatusTag status={group.status} />,
            },
        ],
        [],
    )

    const bagColumns: ColumnsType<IssuedHandoverBagDto> = useMemo(
        () => [
            {
                title: 'MÃ TÚI MÁU',
                dataIndex: 'barcode',
                key: 'barcode',
                render: (barcode: string) => (
                    <div className="handover-code-cell" style={{ whiteSpace: 'nowrap' }}>
                        <span className="handover-code-mono" style={{ whiteSpace: 'nowrap' }}>{barcode}</span>
                        <Tooltip title="Sao chép mã túi máu">
                            <Button
                                type="text"
                                size="small"
                                icon={<CopyOutlined />}
                                onClick={() => onCopyBarcode(barcode)}
                            />
                        </Tooltip>
                    </div>
                ),
            },
            {
                title: 'NHÓM MÁU',
                dataIndex: 'bloodGroup',
                key: 'bloodGroup',
                align: 'center',
                width: 90,
                render: (group: string) => <BloodGroupTag value={group} size="sm" />,
            },
            {
                title: 'CHẾ PHẨM / THỂ TÍCH',
                key: 'component',
                render: (_, row) => (
                    <div>
                        <div style={{ fontWeight: 600, color: 'var(--c-text)' }}>{row.componentTypeName}</div>
                        <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                            {row.componentTypeCode} - {row.volumeMl} ml
                        </div>
                    </div>
                ),
            },
            {
                title: 'NGƯỜI & GIỜ BÀN GIAO',
                key: 'handoverMeta',
                render: (_, row) => (
                    <div>
                        <div style={{ fontSize: 'var(--text-xs)', fontWeight: 600, color: 'var(--c-text)' }}>
                            {row.issuedByName || 'KTV BBNK'}
                        </div>
                        <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                            {row.issuedAt ? formatDateTime(row.issuedAt) : '—'}
                        </div>
                        {row.receivedByName && (
                            <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-secondary)' }}>
                                Nhận: {row.receivedByName}
                            </div>
                        )}
                    </div>
                ),
            },
            {
                title: 'NGÀY LẤY / HẠN DÙNG',
                key: 'dates',
                render: (_, row) => (
                    <div style={{ fontSize: 'var(--text-xs)' }}>
                        <div style={{ color: 'var(--c-text-secondary)' }}>Lấy: {formatDateTime(row.collectedAt)}</div>
                        <div style={{ color: 'var(--c-text)', fontWeight: 500 }}>Hạn: {formatDateTime(row.expiredAt)}</div>
                    </div>
                ),
            },
            {
                title: 'TRẠNG THÁI',
                dataIndex: 'status',
                key: 'status',
                align: 'center',
                width: 130,
                render: (s: string) => <BagStatusTag status={s} />,
            },
            {
                title: 'TRA CỨU',
                key: 'actions',
                align: 'right',
                width: 110,
                render: (_, row) => (
                    <Button
                        size="small"
                        icon={<EyeOutlined />}
                        onClick={() => onOpenDetailDrawer(row)}
                    >
                        Chi tiết
                    </Button>
                ),
            },
        ],
        [onCopyBarcode, onOpenDetailDrawer],
    )

    const renderExpandedBags = useCallback(
        (group: HandedOverRequestGroup) => (
            <div
                className={`handover-expand-collapse ${
                    openExpandedKeys.includes(group.requestId) ? 'is-open' : ''
                }`}
            >
                <div className="handover-expand-collapse__inner">
                    <div className="handover-expand-collapse__content">
                        <Table<IssuedHandoverBagDto>
                            size="small"
                            columns={bagColumns}
                            dataSource={group.bags}
                            rowKey="bagId"
                            pagination={false}
                        />
                    </div>
                </div>
            </div>
        ),
        [bagColumns, openExpandedKeys],
    )

    return (
        <div style={{ display: 'grid', gap: 14 }}>
            <div className="handover-list-toolbar">
                <div className="handover-list-filters">
                    <Input
                        allowClear
                        placeholder="Tìm theo mã barcode túi máu..."
                        prefix={<SearchOutlined style={{ color: 'var(--c-text-subtle)' }} />}
                        value={search}
                        onChange={(e) => onSearchChange(e.target.value)}
                        style={{ width: 240 }}
                    />
                    <Select
                        value={status}
                        options={HANDED_OVER_STATUS_OPTIONS}
                        style={{ width: 270 }}
                        onChange={onStatusChange}
                    />
                    <Select
                        value={bloodGroup}
                        options={BLOOD_GROUP_OPTIONS}
                        style={{ width: 165 }}
                        onChange={onBloodGroupChange}
                    />
                    <Select
                        value={component}
                        options={COMPONENT_OPTIONS}
                        style={{ width: 200 }}
                        onChange={onComponentChange}
                    />
                </div>
                <span style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                    Nhấn vào từng đơn yêu cầu để xem chi tiết các túi máu đã bàn giao.
                </span>
            </div>

            {!canApprove ? (
                <Alert
                    type="warning"
                    showIcon
                    message="Tài khoản chưa có quyền tra cứu danh sách túi máu đã bàn giao."
                />
            ) : (
                <Table<HandedOverRequestGroup>
                    className="handover-request-expand-table"
                    columns={requestColumns}
                    dataSource={groupedRequests}
                    rowKey="requestId"
                    loading={loading}
                    onRow={(record) => ({
                        onClick: () => toggleRow(record.requestId),
                        style: { cursor: 'pointer' },
                    })}
                    expandable={{
                        expandedRowKeys: mountedExpandedKeys,
                        expandIcon: ({ record }) => {
                            const isOpen = openExpandedKeys.includes(record.requestId)
                            return (
                                <Button
                                    type="text"
                                    size="small"
                                    aria-label={isOpen ? 'Thu gọn danh sách túi máu' : 'Mở danh sách túi máu'}
                                    icon={
                                        <RightOutlined
                                            style={{
                                                fontSize: 11,
                                                transition: 'transform 0.24s ease',
                                                transform: isOpen ? 'rotate(90deg)' : 'rotate(0deg)',
                                            }}
                                        />
                                    }
                                    onClick={(e) => {
                                        e.stopPropagation()
                                        toggleRow(record.requestId)
                                    }}
                                />
                            )
                        },
                        expandedRowRender: renderExpandedBags,
                    }}
                    locale={{
                        emptyText: (
                            <Empty
                                image={Empty.PRESENTED_IMAGE_SIMPLE}
                                description="Chưa có túi máu nào phù hợp với bộ lọc đã bàn giao."
                            />
                        ),
                    }}
                    pagination={{
                        current: page,
                        pageSize: 10,
                        total: totalCount,
                        showSizeChanger: false,
                        onChange: onPageChange,
                        showTotal: () => `${groupedRequests.length} đơn (${totalCount} túi đã bàn giao)`,
                    }}
                />
            )}
        </div>
    )
}
