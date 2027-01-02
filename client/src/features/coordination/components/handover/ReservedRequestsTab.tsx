import { useCallback, useMemo } from 'react'
import { Alert, Button, Empty, Input, Select, Table, Tooltip } from 'antd'
import type { ColumnsType } from 'antd/es/table'
import { CopyOutlined, EyeOutlined, QrcodeOutlined, RightOutlined, SearchOutlined } from '@ant-design/icons'
import { getIssuanceModeMeta, getStatusMeta, getStatusTone } from '@/features/clinical/format'
import { BloodGroupTag, StatusPill, UrgencyTag } from '@/shared/components'
import { formatDateTime } from '@/shared/formatters/date'
import { formatMl } from '@/shared/utils/volumePolicy'
import type {
    HandoverSessionDto,
    ReservedHandoverBagDto,
    ReservedHandoverRequestDto,
} from '../../types'
import { getCrossmatchOverallMeta } from '../../crossmatchTypes'
import { URGENCY_FILTER_OPTIONS } from './handoverConstants'
import { useExpandableRows } from './useExpandableRows'

interface ReservedRequestsTabProps {
    canApprove: boolean
    loading: boolean
    allRequests: ReservedHandoverRequestDto[]
    filteredRequests: ReservedHandoverRequestDto[]
    pendingSessions: HandoverSessionDto[]
    pendingBagSessionMap: Map<string, HandoverSessionDto>
    search: string
    urgency: string
    selectedRequestFilterId: string
    openBatchPending: boolean
    nowMs: number
    onSearchChange: (val: string) => void
    onUrgencyChange: (val: string) => void
    onRequestFilterChange: (val: string) => void
    onOpenRequestBatch: (req: ReservedHandoverRequestDto) => void
    onResumePreparingSession: (sessionId: string) => void
    onNavigateToDetail: (url: string) => void
    onCopyBarcode: (barcode: string) => void
}

const RESERVATION_WARNING_MS = 4 * 60 * 60 * 1000

function formatRemainingDuration(remainingMs: number): string {
    const totalMinutes = Math.max(0, Math.floor(remainingMs / 60_000))
    const hours = Math.floor(totalMinutes / 60)
    const minutes = totalMinutes % 60
    if (hours > 0) {
        return `Còn ${hours}g ${minutes}p`
    }
    return `Còn ${minutes} phút`
}

export default function ReservedRequestsTab({
    canApprove,
    loading,
    allRequests,
    filteredRequests,
    pendingSessions,
    pendingBagSessionMap,
    search,
    urgency,
    selectedRequestFilterId,
    openBatchPending,
    nowMs,
    onSearchChange,
    onUrgencyChange,
    onRequestFilterChange,
    onOpenRequestBatch,
    onResumePreparingSession,
    onNavigateToDetail,
    onCopyBarcode,
}: ReservedRequestsTabProps) {
    const { mountedExpandedKeys, openExpandedKeys, toggleRow } = useExpandableRows()

    const requestFilterOptions = useMemo(
        () => [
            { value: 'ALL' as const, label: `Tất cả đơn yêu cầu (${allRequests.length})` },
            ...allRequests.map((r) => ({
                value: r.requestId,
                label: `${r.requestCode} - ${r.patientName} (${r.totalReservedBags} túi)`,
            })),
        ],
        [allRequests],
    )

    const requestColumns: ColumnsType<ReservedHandoverRequestDto> = useMemo(
        () => [
            {
                title: 'ĐƠN YÊU CẦU',
                key: 'requestCode',
                width: 210,
                render: (_, req) => (
                    <div style={{ display: 'grid', gap: 4 }}>
                        <div className="handover-code-cell">
                            <span className="handover-code-mono">{req.requestCode}</span>
                        </div>
                        <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', alignItems: 'center' }}>
                            <UrgencyTag level={req.urgencyLevel} />
                            {req.issuanceMode && req.issuanceMode !== 'FULL_CROSSMATCH' && (
                                <StatusPill tone={getIssuanceModeMeta(req.issuanceMode).tone} dot={false}>
                                    {getIssuanceModeMeta(req.issuanceMode).shortLabel}
                                </StatusPill>
                            )}
                        </div>
                    </div>
                ),
            },
            {
                title: 'NGƯỜI BỆNH / KHOA',
                key: 'patient',
                render: (_, req) => (
                    <div style={{ display: 'grid', gap: 2 }}>
                        <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
                            <strong style={{ color: 'var(--c-text)' }}>{req.patientName}</strong>
                            <span className="text-mono" style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                                ({req.patientCode})
                            </span>
                        </div>
                        <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
                            <BloodGroupTag value={req.patientBloodType} size="sm" />
                            <span style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                                {req.departmentName || 'Khoa điều trị'} - BS {req.doctorName || '—'}
                            </span>
                        </div>
                    </div>
                ),
            },
            {
                title: 'TÚI ĐANG GIỮ CHỖ',
                key: 'bagSummary',
                width: 240,
                render: (_, req) => {
                    const reservedMl =
                        req.totalReservedVolumeMl ?? req.bags.reduce((sum, b) => sum + b.volumeMl, 0)
                    return (
                        <div style={{ display: 'flex', flexDirection: 'column', gap: 4 }}>
                            <div style={{ fontSize: 'var(--text-xs)', fontWeight: 600, color: 'var(--c-text)' }}>
                                {formatMl(reservedMl)}
                                {req.totalRequestedVolumeMl ? ` / ${formatMl(req.totalRequestedVolumeMl)}` : ''} ({req.totalReservedBags} túi)
                            </div>
                            <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6 }}>
                                <StatusPill tone={req.readyForSessionCount > 0 ? 'info' : 'neutral'} dot={false}>
                                    {req.readyForSessionCount} sẵn sàng mở lô
                                </StatusPill>
                                {req.inPendingSessionCount > 0 && (
                                    <StatusPill tone="warning">
                                        {req.inPendingSessionCount} đang trong lô
                                    </StatusPill>
                                )}
                            </div>
                        </div>
                    )
                },
            },
            {
                title: 'TRẠNG THÁI ĐƠN',
                dataIndex: 'requestStatus',
                key: 'requestStatus',
                align: 'center',
                width: 150,
                render: (status: ReservedHandoverRequestDto['requestStatus']) => (
                    <StatusPill tone={getStatusTone(status)}>
                        {getStatusMeta(status).label}
                    </StatusPill>
                ),
            },
            {
                title: 'THAO TÁC',
                key: 'actions',
                align: 'right',
                width: 220,
                render: (_, req) => {
                    const readyValidBags = req.bags.filter(
                        (b) => !b.isExpired && !b.activeSessionId && !pendingBagSessionMap.has(b.barcode.trim().toLowerCase()),
                    )
                    const activeSessionForReq = pendingSessions.find((s) => s.requestId === req.requestId)

                    return (
                        <div
                            style={{ display: 'inline-flex', gap: 6 }}
                            onClick={(e) => e.stopPropagation()}
                        >
                            {readyValidBags.length > 0 && (
                                <Button
                                    type="primary"
                                    size="small"
                                    icon={<QrcodeOutlined />}
                                    loading={openBatchPending}
                                    disabled={!canApprove}
                                    onClick={() => onOpenRequestBatch(req)}
                                >
                                    Mở lô xuất ({readyValidBags.length})
                                </Button>
                            )}
                            {activeSessionForReq && (
                                <Button
                                    size="small"
                                    icon={<EyeOutlined />}
                                    onClick={() => {
                                        if (activeSessionForReq.status === 'PREPARING') {
                                            onResumePreparingSession(activeSessionForReq.handoverSessionId)
                                        } else {
                                            const code = activeSessionForReq.batchCode || activeSessionForReq.sessionCode
                                            onNavigateToDetail(
                                                `/coordination/handover/${encodeURIComponent(code)}?sessionId=${activeSessionForReq.handoverSessionId}`,
                                            )
                                        }
                                    }}
                                >
                                    {activeSessionForReq.status === 'PREPARING' ? 'Quét đóng lô' : 'Theo dõi lô'}
                                </Button>
                            )}
                        </div>
                    )
                },
            },
        ],
        [
            canApprove,
            onNavigateToDetail,
            onOpenRequestBatch,
            onResumePreparingSession,
            openBatchPending,
            pendingBagSessionMap,
            pendingSessions,
        ],
    )

    const bagColumns: ColumnsType<ReservedHandoverBagDto> = useMemo(
        () => [
            {
                title: 'MÃ TÚI MÁU',
                dataIndex: 'barcode',
                key: 'barcode',
                width: 195,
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
                dataIndex: 'bloodType',
                key: 'bloodType',
                align: 'center',
                width: 90,
                render: (group: string) => <BloodGroupTag value={group} size="sm" />,
            },
            {
                title: 'CHẾ PHẨM / THỂ TÍCH',
                key: 'component',
                width: 210,
                render: (_, bag) => (
                    <div>
                        <div style={{ fontWeight: 600, color: 'var(--c-text)' }}>{bag.componentName}</div>
                        <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                            {bag.componentCode} - {bag.volumeMl} ml
                        </div>
                    </div>
                ),
            },
            {
                title: 'VỊ TRÍ LƯU TRỮ',
                dataIndex: 'locationName',
                key: 'locationName',
                width: 210,
                render: (loc?: string | null) =>
                    loc ? <StatusPill tone="info" dot={false}>{loc}</StatusPill> : <span style={{ color: 'var(--c-text-subtle)' }}>—</span>,
            },
            {
                title: 'HẠN SỬ DỤNG',
                dataIndex: 'expiredAt',
                key: 'expiredAt',
                width: 165,
                render: (expiredAt: string, bag) => {
                    const expired = bag.isExpired || new Date(expiredAt).getTime() <= nowMs
                    return (
                        <div style={{ whiteSpace: 'nowrap' }}>
                            <div style={{ color: expired ? 'var(--c-danger)' : 'var(--c-text)', fontWeight: expired ? 600 : 500 }}>
                                {formatDateTime(expiredAt)}
                            </div>
                            {expired && <StatusPill tone="danger">Đã hết hạn</StatusPill>}
                        </div>
                    )
                },
            },
            {
                title: 'HẠN GIỮ CHỖ',
                dataIndex: 'reservationExpiresAt',
                key: 'reservationExpiresAt',
                width: 175,
                render: (reservationExpiresAt?: string | null) => {
                    if (!reservationExpiresAt) {
                        return <span style={{ color: 'var(--c-text-subtle)' }}>—</span>
                    }
                    const remainingMs = new Date(reservationExpiresAt).getTime() - nowMs
                    const isOverdue = remainingMs <= 0
                    const isSoon = !isOverdue && remainingMs <= RESERVATION_WARNING_MS
                    return (
                        <div style={{ whiteSpace: 'nowrap', display: 'grid', gap: 2 }}>
                            <div
                                style={{
                                    color: isOverdue
                                        ? 'var(--c-danger)'
                                        : isSoon
                                          ? 'var(--c-warning)'
                                          : 'var(--c-text)',
                                    fontWeight: isOverdue || isSoon ? 600 : 500,
                                }}
                            >
                                {formatDateTime(reservationExpiresAt)}
                            </div>
                            {isOverdue ? (
                                <StatusPill tone="danger">Quá hạn (chờ tự nhả)</StatusPill>
                            ) : isSoon ? (
                                <StatusPill tone="warning">Sắp hết hạn - {formatRemainingDuration(remainingMs)}</StatusPill>
                            ) : (
                                <span style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                                    {formatRemainingDuration(remainingMs)}
                                </span>
                            )}
                        </div>
                    )
                },
            },
            {
                title: 'HÒA HỢP (CROSS-MATCH)',
                key: 'crossmatch',
                width: 190,
                render: (_, bag) => {
                    const meta = getCrossmatchOverallMeta(bag.crossmatchStatus)
                    const tone =
                        bag.crossmatchStatus
                            ? meta.tone
                            : bag.canDispatchByCrossmatch
                              ? 'danger'
                              : 'warning'
                    return (
                        <div style={{ display: 'flex', flexDirection: 'column', gap: 2, alignItems: 'flex-start' }}>
                            <Tooltip title={bag.crossmatchBlockReason || undefined}>
                                <span>
                                    <StatusPill tone={tone} dot={false}>
                                        {bag.crossmatchStatusText || meta.label}
                                    </StatusPill>
                                </span>
                            </Tooltip>
                        </div>
                    )
                },
            },
            {
                title: 'TRẠNG THÁI LÔ',
                key: 'sessionState',
                width: 210,
                render: (_, bag) => {
                    const activeSession = pendingBagSessionMap.get(bag.barcode.trim().toLowerCase())
                    const sessionCode = activeSession?.batchCode || activeSession?.sessionCode || bag.activeSessionCode
                    return sessionCode ? (
                        <StatusPill tone="warning">
                            {activeSession?.status === 'PREPARING' ? `Đang đóng ${sessionCode}` : `Đã xuất ${sessionCode}`}
                        </StatusPill>
                    ) : (
                        <StatusPill tone="success" dot={false}>Sẵn sàng mở lô</StatusPill>
                    )
                },
            },
            {
                title: 'THAO TÁC',
                key: 'actions',
                align: 'right',
                fixed: 'right',
                width: 110,
                render: (_, bag) => {
                    const activeSession = pendingBagSessionMap.get(bag.barcode.trim().toLowerCase())
                    const sessionId = activeSession?.handoverSessionId || bag.activeSessionId
                    const targetCode = activeSession?.batchCode || bag.barcode
                    return (
                        <Button
                            size="small"
                            icon={<EyeOutlined />}
                            onClick={() =>
                                onNavigateToDetail(
                                    sessionId
                                        ? `/coordination/handover/${encodeURIComponent(targetCode)}?sessionId=${sessionId}`
                                        : `/coordination/handover/${encodeURIComponent(bag.barcode)}`,
                                )
                            }
                        >
                            {sessionId ? 'Vào lô' : 'Chi tiết'}
                        </Button>
                    )
                },
            },
        ],
        [nowMs, onCopyBarcode, onNavigateToDetail, pendingBagSessionMap],
    )

    const renderExpandedBags = useCallback(
        (record: ReservedHandoverRequestDto) => (
            <div
                className={`handover-expand-collapse ${
                    openExpandedKeys.includes(record.requestId) ? 'is-open' : ''
                }`}
            >
                <div className="handover-expand-collapse__inner">
                    <div className="handover-expand-collapse__content">
                        <Table<ReservedHandoverBagDto>
                            size="small"
                            columns={bagColumns}
                            dataSource={record.bags}
                            rowKey="bagId"
                            pagination={false}
                            scroll={{ x: 1480 }}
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
                        placeholder="Tìm mã đơn, tên/mã NB, khoa hoặc barcode..."
                        prefix={<SearchOutlined style={{ color: 'var(--c-text-subtle)' }} />}
                        value={search}
                        onChange={(e) => onSearchChange(e.target.value)}
                        style={{ width: 290 }}
                    />
                    <Select
                        showSearch
                        optionFilterProp="label"
                        value={selectedRequestFilterId}
                        options={requestFilterOptions}
                        style={{ width: 280 }}
                        onChange={onRequestFilterChange}
                    />
                    <Select
                        value={urgency}
                        options={URGENCY_FILTER_OPTIONS}
                        style={{ width: 190 }}
                        onChange={onUrgencyChange}
                    />
                </div>
                <span style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                    Bấm &quot;Mở lô xuất&quot; trên đơn để tải danh sách túi và bắt đầu quét đóng lô.
                </span>
            </div>

            {!canApprove ? (
                <Alert
                    type="warning"
                    showIcon
                    message="Tài khoản chưa có quyền xem danh sách đơn yêu cầu bàn giao."
                />
            ) : (
                <Table<ReservedHandoverRequestDto>
                    className="handover-request-expand-table"
                    columns={requestColumns}
                    dataSource={filteredRequests}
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
                                description="Hiện không có đơn yêu cầu nào có túi máu đang giữ chỗ."
                            />
                        ),
                    }}
                    pagination={{
                        pageSize: 10,
                        showTotal: (total, range) => `${range[0]}–${range[1]} / ${total} đơn yêu cầu`,
                    }}
                />
            )}
        </div>
    )
}
