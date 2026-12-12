import { useCallback, useMemo } from 'react'
import { Alert, Button, Empty, Spin, Table } from 'antd'
import type { ColumnsType } from 'antd/es/table'
import {
    ClockCircleOutlined,
    CloseCircleOutlined,
    EyeOutlined,
    PrinterOutlined,
    QrcodeOutlined,
    RightOutlined,
} from '@ant-design/icons'
import { BloodGroupTag, StatusPill, UrgencyTag } from '@/shared/components'
import { computeRemainingSeconds, formatCountdown, formatDateTime } from '@/shared/formatters/date'
import type { HandoverSessionDto } from '../../types'
import { useExpandableRows } from './useExpandableRows'

interface PendingSessionRequestGroup {
    requestId: string
    requestCode: string
    urgencyLevel: HandoverSessionDto['urgencyLevel']
    patientName: string
    patientCode: string
    patientBloodType: string
    departmentName?: string | null
    doctorName?: string | null
    sessions: HandoverSessionDto[]
    totalBags: number
    preparingCount: number
    dispatchedCount: number
}

interface PendingSessionsTabProps {
    sessions: HandoverSessionDto[]
    loading: boolean
    canApprove: boolean
    displayName: string
    nowMs: number
    onResumePreparingSession: (sessionId: string) => void
    onOpenSlipModal: (session: HandoverSessionDto) => void
    onNavigateToDetail: (url: string) => void
    onRequestCancelSession: (session: HandoverSessionDto) => void
}

export default function PendingSessionsTab({
    sessions,
    loading,
    canApprove,
    displayName,
    nowMs,
    onResumePreparingSession,
    onOpenSlipModal,
    onNavigateToDetail,
    onRequestCancelSession,
}: PendingSessionsTabProps) {
    const { mountedExpandedKeys, openExpandedKeys, toggleRow } = useExpandableRows()

    const groupedRequests = useMemo<PendingSessionRequestGroup[]>(() => {
        const map = new Map<string, PendingSessionRequestGroup>()
        for (const s of sessions) {
            const existing = map.get(s.requestId)
            if (existing) {
                existing.sessions.push(s)
                existing.totalBags += s.totalItemsCount
                if (s.status === 'PREPARING') existing.preparingCount += 1
                if (s.status === 'DISPATCHED') existing.dispatchedCount += 1
            } else {
                map.set(s.requestId, {
                    requestId: s.requestId,
                    requestCode: s.requestCode,
                    urgencyLevel: s.urgencyLevel,
                    patientName: s.patientName,
                    patientCode: s.patientCode,
                    patientBloodType: s.patientBloodType,
                    departmentName: s.departmentName,
                    doctorName: s.doctorName,
                    sessions: [s],
                    totalBags: s.totalItemsCount,
                    preparingCount: s.status === 'PREPARING' ? 1 : 0,
                    dispatchedCount: s.status === 'DISPATCHED' ? 1 : 0,
                })
            }
        }
        return Array.from(map.values())
    }, [sessions])

    const columns: ColumnsType<PendingSessionRequestGroup> = useMemo(
        () => [
            {
                title: 'ĐƠN YÊU CẦU',
                key: 'requestCode',
                width: 200,
                render: (_, group) => (
                    <div style={{ display: 'grid', gap: 4 }}>
                        <div className="handover-code-cell">
                            <span className="handover-code-mono">{group.requestCode}</span>
                        </div>
                        <div>
                            <UrgencyTag level={group.urgencyLevel} />
                        </div>
                    </div>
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
                            <BloodGroupTag value={group.patientBloodType} size="sm" />
                            <span style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                                {group.departmentName || 'Khoa điều trị'} - BS {group.doctorName || '—'}
                            </span>
                        </div>
                    </div>
                ),
            },
            {
                title: 'LÔ & SỐ TÚI',
                key: 'summary',
                width: 230,
                render: (_, group) => (
                    <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6 }}>
                        <StatusPill tone="info" dot={false}>
                            {group.sessions.length} lô · {group.totalBags} túi
                        </StatusPill>
                        {group.preparingCount > 0 && (
                            <StatusPill tone="primary">
                                {group.preparingCount} đang đóng
                            </StatusPill>
                        )}
                        {group.dispatchedCount > 0 && (
                            <StatusPill tone="warning">
                                {group.dispatchedCount} chờ nhận
                            </StatusPill>
                        )}
                    </div>
                ),
            },
            {
                title: 'TRẠNG THÁI CHỜ',
                key: 'countdown',
                width: 190,
                render: (_, group) => {
                    const dispatched = group.sessions.filter((s) => s.status === 'DISPATCHED')
                    if (dispatched.length > 0) {
                        const minRemaining = Math.min(
                            ...dispatched.map((s) => computeRemainingSeconds(s.expiresAt, nowMs)),
                        )
                        const isExpiring = minRemaining <= 60
                        return (
                            <StatusPill tone={isExpiring ? 'danger' : 'warning'} pulse={minRemaining > 0}>
                                <ClockCircleOutlined />{' '}
                                {minRemaining > 0 ? `Còn ${formatCountdown(minRemaining)}` : 'Chờ Lâm sàng nhận'}
                            </StatusPill>
                        )
                    }
                    const prep = group.sessions[0]
                    return (
                        <StatusPill tone="primary">
                            Đang quét ({prep.scannedItemsCount}/{prep.totalItemsCount})
                        </StatusPill>
                    )
                },
            },
            {
                title: 'THAO TÁC',
                key: 'actions',
                align: 'right',
                width: 200,
                render: (_, group) => {
                    const single = group.sessions.length === 1 ? group.sessions[0] : null
                    return (
                        <div
                            style={{ display: 'inline-flex', gap: 6 }}
                            onClick={(e) => e.stopPropagation()}
                        >
                            {single && single.status === 'PREPARING' && (
                                <Button
                                    type="primary"
                                    size="small"
                                    icon={<QrcodeOutlined />}
                                    onClick={() => onResumePreparingSession(single.handoverSessionId)}
                                >
                                    Tiếp tục quét
                                </Button>
                            )}
                            {single && single.status === 'DISPATCHED' && (
                                <Button
                                    type="primary"
                                    size="small"
                                    icon={<PrinterOutlined />}
                                    onClick={() => onOpenSlipModal(single)}
                                >
                                    In mã lô
                                </Button>
                            )}
                            <Button
                                size="small"
                                onClick={() => toggleRow(group.requestId)}
                            >
                                {openExpandedKeys.includes(group.requestId) ? 'Thu gọn' : `Xem ${group.sessions.length} lô`}
                            </Button>
                        </div>
                    )
                },
            },
        ],
        [nowMs, onOpenSlipModal, onResumePreparingSession, openExpandedKeys, toggleRow],
    )

    const renderExpandedSessions = useCallback(
        (group: PendingSessionRequestGroup) => (
            <div
                className={`handover-expand-collapse ${
                    openExpandedKeys.includes(group.requestId) ? 'is-open' : ''
                }`}
            >
                <div className="handover-expand-collapse__inner">
                    <div className="handover-expand-collapse__content">
                        <div className="handover-session-list">
                            {group.sessions.map((session) => {
                                const remaining = computeRemainingSeconds(session.expiresAt, nowMs)
                                const isPreparing = session.status === 'PREPARING'
                                const isExpiring = !isPreparing && remaining <= 60
                                const batchCode = session.batchCode || session.sessionCode
                                return (
                                    <div key={session.handoverSessionId} className="handover-session-card">
                                        <div className="handover-session-card__head">
                                            <div>
                                                <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                                                    <span className="handover-code-mono">{batchCode}</span>
                                                    <StatusPill tone={isPreparing ? 'primary' : 'info'}>
                                                        {isPreparing
                                                            ? `Đang quét (${session.scannedItemsCount}/${session.totalItemsCount})`
                                                            : 'Đã chốt xuất kho'}
                                                    </StatusPill>
                                                </div>
                                            </div>
                                            <div className="handover-session-card__badges">
                                                {!isPreparing && (
                                                    <StatusPill tone={isExpiring ? 'danger' : 'warning'} pulse={remaining > 0}>
                                                        <ClockCircleOutlined />{' '}
                                                        {remaining > 0 ? `Còn ${formatCountdown(remaining)}` : 'Chờ Lâm sàng nhận'}
                                                    </StatusPill>
                                                )}
                                            </div>
                                        </div>

                                        <div className="handover-session-items">
                                            {session.items.map((item) => (
                                                <div
                                                    key={item.allocationId}
                                                    className={`handover-session-chip ${item.isScannedAtDispatch ? 'is-matched' : ''}`}
                                                >
                                                    <span className="text-mono" style={{ fontWeight: 700, color: 'var(--c-text)' }}>
                                                        {item.isScannedAtDispatch ? '✓ ' : ''}
                                                        {item.barcode}
                                                    </span>
                                                    <span>
                                                        {item.componentCode} - {item.bloodType} - {item.volumeMl}ml
                                                    </span>
                                                    {item.locationName && (
                                                        <span style={{ color: 'var(--c-primary)' }}>
                                                            ({item.locationName})
                                                        </span>
                                                    )}
                                                </div>
                                            ))}
                                        </div>

                                        <div className="handover-session-card__foot">
                                            <span style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                                                Mở lúc {formatDateTime(session.createdAt)} bởi {session.initiatedByName || displayName}
                                                {session.dispatchedAt ? ` · Chốt xuất ${formatDateTime(session.dispatchedAt)}` : ''}
                                            </span>
                                            <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                                                {isPreparing ? (
                                                    <Button
                                                        type="primary"
                                                        size="small"
                                                        icon={<QrcodeOutlined />}
                                                        onClick={() => onResumePreparingSession(session.handoverSessionId)}
                                                    >
                                                        Tiếp tục quét túi
                                                    </Button>
                                                ) : (
                                                    <Button
                                                        type="primary"
                                                        size="small"
                                                        icon={<PrinterOutlined />}
                                                        onClick={() => onOpenSlipModal(session)}
                                                    >
                                                        In phiếu mã lô
                                                    </Button>
                                                )}
                                                <Button
                                                    size="small"
                                                    icon={<EyeOutlined />}
                                                    onClick={() =>
                                                        onNavigateToDetail(
                                                            `/coordination/handover/${encodeURIComponent(batchCode)}?sessionId=${session.handoverSessionId}`,
                                                        )
                                                    }
                                                >
                                                    Chi tiết lô
                                                </Button>
                                                <Button
                                                    size="small"
                                                    danger
                                                    icon={<CloseCircleOutlined />}
                                                    disabled={!canApprove}
                                                    onClick={() => onRequestCancelSession(session)}
                                                >
                                                    Hủy lô
                                                </Button>
                                            </div>
                                        </div>
                                    </div>
                                )
                            })}
                        </div>
                    </div>
                </div>
            </div>
        ),
        [
            canApprove,
            displayName,
            nowMs,
            onNavigateToDetail,
            onOpenSlipModal,
            onRequestCancelSession,
            onResumePreparingSession,
            openExpandedKeys,
        ],
    )

    return (
        <div style={{ display: 'grid', gap: 14 }}>
            <Alert
                type="info"
                showIcon
                message="Theo dõi trạng thái Lô bàn giao theo Đơn yêu cầu"
                description="Lô ở trạng thái PREPARING cần quét đủ từng túi và bấm 'Chốt xuất kho & Tạo mã lô'. Lô DISPATCHED đã khóa danh sách và sẵn sàng để Lâm sàng quét mã lô 1 lần nhận hàng."
            />

            {loading ? (
                <div style={{ padding: 36, textAlign: 'center' }}>
                    <Spin tip="Đang tải danh sách lô bàn giao..." />
                </div>
            ) : groupedRequests.length === 0 ? (
                <Empty
                    image={Empty.PRESENTED_IMAGE_SIMPLE}
                    description="Hiện không có lô bàn giao nào đang đóng gói hoặc chờ Lâm sàng nhận."
                />
            ) : (
                <Table<PendingSessionRequestGroup>
                    className="handover-request-expand-table"
                    columns={columns}
                    dataSource={groupedRequests}
                    rowKey="requestId"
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
                                    aria-label={isOpen ? 'Thu gọn danh sách lô' : 'Mở danh sách lô'}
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
                        expandedRowRender: renderExpandedSessions,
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
