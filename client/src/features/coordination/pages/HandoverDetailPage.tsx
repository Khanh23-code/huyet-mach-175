import { useEffect, useMemo, useState } from 'react'
import { Alert, App, Button, Input, Modal, Result, Spin, Table } from 'antd'
import type { ColumnsType } from 'antd/es/table'
import {
    ArrowLeftOutlined,
    CheckCircleOutlined,
    ClockCircleOutlined,
    CloseCircleOutlined,
    InboxOutlined,
    PrinterOutlined,
    QrcodeOutlined,
} from '@ant-design/icons'
import { useLocation, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { useCurrentUser } from '@/features/auth/useCurrentUser'
import { usePermission } from '@/features/auth/usePermission'
import { PERMISSIONS } from '@/config/permissions'
import { stockApi } from '@/features/inventory/stockApi'
import type { BagScan } from '@/features/inventory/stockTypes'
import { parseApiError } from '@/services/apiError'
import { computeRemainingSeconds, formatCountdown, formatDateTime } from '@/shared/formatters/date'
import { getStatusMeta, getStatusTone } from '@/features/clinical/format'
import { playScanBeep, printBatchLabelSlip } from '@/shared/utils/scanSound'
import {
    BarcodeScanBox,
    BarcodeSvg,
    BloodGroupTag,
    PageContainer,
    PageHeader,
    StatusPill,
    UrgencyTag,
} from '@/shared/components'
import {
    useCancelHandoverSession,
    useDispatchHandoverBatch,
    useHandoverBatchByCode,
    useHandoverSessionDetail,
    useOpenHandoverBatch,
    usePendingHandoverSessions,
    useReservedHandoverRequests,
    useScanBagForDispatch,
} from '../hooks'
import type { HandoverSessionDto, HandoverSessionItemDto, HandoverSessionStatus } from '../types'
import '@/shared/styles/HandoverLayout.css'

interface LocationState {
    scannedBag?: BagScan
    session?: HandoverSessionDto
}

function getSessionStatusBadge(status: HandoverSessionStatus): {
    label: string
    tone: 'info' | 'success' | 'warning' | 'danger' | 'primary'
} {
    switch (status) {
        case 'PREPARING':
            return { label: 'Đang quét đóng gói lô', tone: 'primary' }
        case 'DISPATCHED':
            return { label: 'Đã chốt xuất kho — Chờ Lâm sàng nhận', tone: 'info' }
        case 'RECEIVED':
            return { label: 'Lâm sàng đã nhận đủ lô', tone: 'success' }
        case 'CANCELLED':
            return { label: 'Đã hủy phiên', tone: 'warning' }
        case 'EXPIRED':
            return { label: 'Đã hết hạn', tone: 'danger' }
        default:
            return { label: 'Đang xử lý', tone: 'info' }
    }
}

export default function HandoverDetailPage() {
    const { message } = App.useApp()
    const navigate = useNavigate()
    const { barcode: rawParam } = useParams<{ barcode: string }>()
    const [searchParams, setSearchParams] = useSearchParams()
    const location = useLocation()
    const state = (location.state as LocationState | null) ?? null

    const { displayName, roleLabel } = useCurrentUser()
    const { can } = usePermission()
    const canApprove = can(PERMISSIONS.BLOOD_REQUEST_APPROVE)

    const openBatchMutation = useOpenHandoverBatch()
    const scanDispatchMutation = useScanBagForDispatch()
    const dispatchBatchMutation = useDispatchHandoverBatch()
    const cancelSessionMutation = useCancelHandoverSession()

    const decodedParam = rawParam ? decodeURIComponent(rawParam).trim() : ''
    const isBatchCodeParam = /^LOT-HO-/i.test(decodedParam)
    const querySessionId = searchParams.get('sessionId')?.trim() || null

    const [bag, setBag] = useState<BagScan | null>(() =>
        !isBatchCodeParam && state?.scannedBag && state.scannedBag.barcode === decodedParam
            ? state.scannedBag
            : null,
    )
    const [loadingBag, setLoadingBag] = useState<boolean>(
        () => !isBatchCodeParam && Boolean(decodedParam) && !(state?.scannedBag && state.scannedBag.barcode === decodedParam),
    )
    const [loadError, setLoadError] = useState<string | null>(null)
    const [createdSessionId, setCreatedSessionId] = useState<string | null>(
        querySessionId || state?.session?.handoverSessionId || null,
    )
    const [scanError, setScanError] = useState<string | null>(null)
    const [actionError, setActionError] = useState<string | null>(null)
    const [cancelModalOpen, setCancelModalOpen] = useState(false)
    const [cancelReason, setCancelReason] = useState('')
    const [slipModalBatch, setSlipModalBatch] = useState<HandoverSessionDto | null>(null)
    const [nowMs, setNowMs] = useState(() => Date.now())

    const pendingSessionsQuery = usePendingHandoverSessions(undefined, {
        enabled: !createdSessionId && !isBatchCodeParam && Boolean(decodedParam),
    })
    const reservedRequestsQuery = useReservedHandoverRequests(undefined, {
        enabled: !isBatchCodeParam && canApprove,
    })

    const matchedPendingSessionId = useMemo(() => {
        if (createdSessionId) return createdSessionId
        if (!decodedParam || isBatchCodeParam) return null
        const normalized = decodedParam.toLowerCase()
        const hit = (pendingSessionsQuery.data ?? []).find(
            (s) =>
                s.batchCode?.toLowerCase() === normalized ||
                s.sessionCode?.toLowerCase() === normalized ||
                s.items.some((i) => i.barcode.trim().toLowerCase() === normalized),
        )
        return hit?.handoverSessionId ?? null
    }, [createdSessionId, decodedParam, isBatchCodeParam, pendingSessionsQuery.data])

    const batchByCodeQuery = useHandoverBatchByCode(isBatchCodeParam ? decodedParam : null, {
        enabled: isBatchCodeParam,
        refetchInterval: (data) => (data?.status === 'DISPATCHED' ? 4000 : false),
    })

    const sessionDetailQuery = useHandoverSessionDetail(matchedPendingSessionId, {
        enabled: !isBatchCodeParam && Boolean(matchedPendingSessionId),
        refetchInterval: (data) => (data?.status === 'DISPATCHED' ? 4000 : false),
    })

    const activeSession = (isBatchCodeParam ? batchByCodeQuery.data : sessionDetailQuery.data) ?? state?.session ?? null

    useEffect(() => {
        if (activeSession?.status !== 'DISPATCHED') return
        const timer = window.setInterval(() => {
            setNowMs(Date.now())
        }, 1000)
        return () => window.clearInterval(timer)
    }, [activeSession?.status])

    useEffect(() => {
        if (isBatchCodeParam) {
            setLoadingBag(false)
            setLoadError(null)
            return
        }
        if (state?.scannedBag && state.scannedBag.barcode === decodedParam) {
            setLoadingBag(false)
            return
        }
        if (!decodedParam) {
            setLoadingBag(false)
            setLoadError('Không có mã barcode túi máu hoặc mã lô để hiển thị.')
            return
        }

        let cancelled = false
        setLoadingBag(true)
        setLoadError(null)

        stockApi
            .scan(decodedParam)
            .then((res) => {
                if (!cancelled) setBag(res)
            })
            .catch((err) => {
                if (!cancelled && !matchedPendingSessionId) {
                    setLoadError(parseApiError(err).message)
                }
            })
            .finally(() => {
                if (!cancelled) setLoadingBag(false)
            })

        return () => {
            cancelled = true
        }
    }, [decodedParam, isBatchCodeParam, matchedPendingSessionId, state])

    const matchedReservedRequest = useMemo(() => {
        if (!bag) return null
        const normalized = bag.barcode.trim().toLowerCase()
        return (
            (reservedRequestsQuery.data ?? []).find((r) =>
                r.bags.some((b) => b.barcode.trim().toLowerCase() === normalized),
            ) ?? null
        )
    }, [bag, reservedRequestsQuery.data])

    const isBagExpired = Boolean(bag && (bag.isExpired || new Date(bag.expiredAt).getTime() <= nowMs))
    const canOpenBatchForBag = Boolean(
        !activeSession &&
            bag &&
            matchedReservedRequest &&
            bag.currentStatus === 'RESERVED' &&
            !bag.isLocked &&
            !bag.isDiscarded &&
            !isBagExpired,
    )

    const handleOpenBatchForRequest = async () => {
        if (!canApprove || !matchedReservedRequest || openBatchMutation.isPending) return
        setActionError(null)
        try {
            const session = await openBatchMutation.mutateAsync({
                requestId: matchedReservedRequest.requestId,
            })
            setCreatedSessionId(session.handoverSessionId)
            setSearchParams({ sessionId: session.handoverSessionId }, { replace: true })
            message.success(`Đã mở lô ${session.batchCode} (${session.totalItemsCount} túi). Vui lòng quét từng túi để đóng thùng!`)
        } catch (err) {
            const msg = parseApiError(err).message
            setActionError(msg)
            message.error(msg)
        }
    }

    const handleScanBagIntoBatch = async (rawBarcode: string) => {
        if (!activeSession || activeSession.status !== 'PREPARING' || scanDispatchMutation.isPending) return
        const bagCode = rawBarcode.trim()
        if (!bagCode) return

        setScanError(null)
        try {
            const updated = await scanDispatchMutation.mutateAsync({
                sessionId: activeSession.handoverSessionId,
                data: { bagCode },
            })
            playScanBeep('success')
            message.success(`Đã xác nhận túi ${bagCode} (${updated.scannedItemsCount}/${updated.totalItemsCount})`)
        } catch (err) {
            playScanBeep('error')
            const msg = parseApiError(err).message
            setScanError(msg)
            message.error(msg)
        }
    }

    const handleDispatchBatch = async () => {
        if (!activeSession || activeSession.status !== 'PREPARING' || dispatchBatchMutation.isPending) return
        setActionError(null)
        try {
            const dispatched = await dispatchBatchMutation.mutateAsync({
                sessionId: activeSession.handoverSessionId,
            })
            playScanBeep('success')
            setSlipModalBatch(dispatched)
            message.success(`Đã chốt xuất kho lô ${dispatched.batchCode}!`)
        } catch (err) {
            playScanBeep('error')
            const msg = parseApiError(err).message
            setActionError(msg)
            message.error(msg)
        }
    }

    const handleCancelSession = async () => {
        if (!activeSession || cancelSessionMutation.isPending) return
        try {
            const res = await cancelSessionMutation.mutateAsync({
                sessionId: activeSession.handoverSessionId,
                data: cancelReason.trim() ? { cancelReason: cancelReason.trim() } : undefined,
            })
            setCancelModalOpen(false)
            setCancelReason('')
            message.success(`Đã hủy lô ${res.batchCode || res.sessionCode}. Toàn bộ túi máu giữ nguyên trạng thái giữ chỗ.`)
        } catch (err) {
            message.error(parseApiError(err).message)
        }
    }

    const handlePrintBatchSlip = (batch: HandoverSessionDto) => {
        const code = batch.batchCode || batch.sessionCode
        printBatchLabelSlip({
            title: 'PHIẾU GIAO NHẬN LÔ MÁU XUẤT KHO',
            batchCode: code,
            metaRows: [
                { label: 'Mã lô (Barcode)', value: code },
                { label: 'Phiếu yêu cầu', value: batch.requestCode },
                { label: 'Người bệnh', value: `${batch.patientName} (${batch.patientCode}) - ${batch.patientBloodType}` },
                { label: 'Khoa / Bác sĩ', value: `${batch.departmentName || '—'} - ${batch.doctorName || '—'}` },
                { label: 'Thời gian chốt xuất', value: formatDateTime(batch.dispatchedAt || batch.createdAt) },
                { label: 'Tổng số túi trong lô', value: `${batch.totalItemsCount} túi` },
            ],
            items: batch.items.map((item) => ({
                barcode: item.barcode,
                detail: `${item.componentName} (${item.componentCode}) · ${item.bloodType} · ${item.volumeMl} ml`,
                extra: `HSD: ${formatDateTime(item.expiredAt)}`,
            })),
        })
    }

    const sessionBadge = activeSession ? getSessionStatusBadge(activeSession.status) : null
    const remainingSeconds =
        activeSession && activeSession.status === 'DISPATCHED'
            ? computeRemainingSeconds(activeSession.expiresAt, nowMs)
            : 0
    const allBagsScanned = Boolean(
        activeSession && activeSession.totalItemsCount > 0 && activeSession.scannedItemsCount >= activeSession.totalItemsCount,
    )

    const batchItemColumns: ColumnsType<HandoverSessionItemDto> = useMemo(
        () => [
            {
                title: 'TÚI MÁU',
                dataIndex: 'barcode',
                key: 'barcode',
                render: (barcode: string) => <span className="handover-code-mono">{barcode}</span>,
            },
            {
                title: 'NHÓM MÁU',
                dataIndex: 'bloodType',
                key: 'bloodType',
                align: 'center',
                width: 100,
                render: (bt: string) => <BloodGroupTag value={bt} size="sm" />,
            },
            {
                title: 'CHẾ PHẨM / THỂ TÍCH',
                key: 'component',
                render: (_, item) => (
                    <div>
                        <div style={{ fontWeight: 600 }}>{item.componentName}</div>
                        <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                            {item.componentCode} · {item.volumeMl} ml
                        </div>
                    </div>
                ),
            },
            {
                title: 'VỊ TRÍ TỦ',
                dataIndex: 'locationName',
                key: 'locationName',
                render: (loc?: string | null) =>
                    loc ? <StatusPill tone="info" dot={false}>{loc}</StatusPill> : '—',
            },
            {
                title: 'KIỂM TRA ĐÓNG LÔ',
                key: 'scanState',
                width: 210,
                render: (_, item) =>
                    item.isScannedAtDispatch ? (
                        <div>
                            <StatusPill tone="success">
                                <CheckCircleOutlined /> Đã quét vào lô
                            </StatusPill>
                            {item.scannedAt && (
                                <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)', marginTop: 2 }}>
                                    {formatDateTime(item.scannedAt)}
                                </div>
                            )}
                        </div>
                    ) : (
                        <StatusPill tone="warning">Chờ quét barcode</StatusPill>
                    ),
            },
        ],
        [],
    )

    const isLoadingInitial = isBatchCodeParam
        ? batchByCodeQuery.isLoading
        : loadingBag && !activeSession && sessionDetailQuery.isLoading

    return (
        <PageContainer className="handover-page">
            <PageHeader
                breadcrumb={[
                    { title: 'Điều phối Kho máu', path: '/coordination/queue' },
                    { title: 'Bàn giao cấp phát máu', path: '/coordination/handover' },
                    { title: activeSession?.batchCode || decodedParam || 'Chi tiết lô bàn giao' },
                ]}
                title="Đóng gói & Bàn giao Lô máu"
                subtitle="Quét từng túi máu vào lô, chốt xuất kho để sinh mã barcode lô và in phiếu giao nhận dán lên thùng lạnh."
                extra={
                    <StatusPill tone={sessionBadge ? sessionBadge.tone : 'info'}>
                        {sessionBadge ? sessionBadge.label : 'Chuẩn bị mở lô xuất kho'}
                    </StatusPill>
                }
            />

            <section className="handover-card">
                <div className="handover-role-bar">
                    <div className="handover-role-info">
                        <div className="handover-role-icon">
                            <InboxOutlined />
                        </div>
                        <div>
                            <div className="handover-role-title">Kỹ thuật viên Khoa Truyền máu</div>
                            <div className="handover-role-sub">
                                {displayName} - {roleLabel || 'Kho Trung tâm'}
                            </div>
                        </div>
                    </div>
                    <span className="handover-role-badge">BBNK</span>
                </div>

                {isLoadingInitial ? (
                    <div style={{ padding: 48, textAlign: 'center' }}>
                        <Spin tip="Đang tải thông tin lô / túi máu..." />
                    </div>
                ) : !activeSession && (loadError || !bag) ? (
                    <Result
                        status="warning"
                        title="Không thể tải thông tin lô / túi máu"
                        subTitle={
                            (batchByCodeQuery.error ? parseApiError(batchByCodeQuery.error).message : null) ||
                            loadError ||
                            'Vui lòng kiểm tra lại mã barcode.'
                        }
                        extra={
                            <Button type="primary" icon={<ArrowLeftOutlined />} onClick={() => navigate('/coordination/handover')}>
                                Quay lại màn hình bàn giao
                            </Button>
                        }
                    />
                ) : (
                    <>
                        {activeSession ? (
                            <>
                                {activeSession.status === 'PREPARING' && (
                                    <Alert
                                        type="info"
                                        showIcon
                                        message={`Đang đóng gói lô ${activeSession.batchCode} (${activeSession.scannedItemsCount}/${activeSession.totalItemsCount} túi đã quét)`}
                                        description="Quét liên tiếp barcode từng túi máu trong danh sách bên dưới. Khi đủ số lượng, bấm 'Chốt xuất kho & Tạo mã lô' để khóa lô và sinh mã barcode lô."
                                    />
                                )}

                                {activeSession.status === 'DISPATCHED' && (
                                    <Alert
                                        type="warning"
                                        showIcon
                                        icon={<ClockCircleOutlined />}
                                        message={`Lô ${activeSession.batchCode} đã chốt xuất kho — Chờ Lâm sàng quét nhận (${remainingSeconds > 0 ? `còn ${formatCountdown(remainingSeconds)}` : 'đang chờ xác nhận'})`}
                                        description="In phiếu mã vạch lô dán lên thùng lạnh. Điều dưỡng khoa lâm sàng chỉ cần quét mã lô 1 lần để nhận toàn bộ túi."
                                    />
                                )}

                                {activeSession.status === 'RECEIVED' && (
                                    <Alert
                                        type="success"
                                        showIcon
                                        message={`Lô ${activeSession.batchCode} đã bàn giao thành công`}
                                        description={`Lâm sàng (${activeSession.confirmedByName || 'Điều dưỡng'}) đã quét mã lô xác nhận nhận đủ ${activeSession.items.length} túi lúc ${formatDateTime(activeSession.confirmedAt)}.`}
                                    />
                                )}

                                {(activeSession.status === 'CANCELLED' || activeSession.status === 'EXPIRED') && (
                                    <Alert
                                        type="error"
                                        showIcon
                                        message={
                                            activeSession.status === 'EXPIRED'
                                                ? `Lô ${activeSession.batchCode} đã quá thời gian chờ`
                                                : `Lô ${activeSession.batchCode} đã hủy`
                                        }
                                        description={
                                            activeSession.cancelReason ||
                                            'Toàn bộ túi máu giữ nguyên trạng thái giữ chỗ để mở lại lô mới.'
                                        }
                                    />
                                )}

                                <div className="handover-detail-box">
                                    <div className="handover-detail-box__header">
                                        <div>
                                            <div className="handover-detail-box__eyebrow">Mã Lô & Phiếu yêu cầu</div>
                                            <div className="handover-detail-box__code">
                                                {activeSession.batchCode || activeSession.sessionCode} · {activeSession.requestCode}
                                            </div>
                                        </div>
                                        <div style={{ display: 'flex', alignItems: 'center', gap: 12 }}>
                                            {activeSession.status !== 'PREPARING' && (
                                                <div style={{ width: 200 }}>
                                                    <BarcodeSvg
                                                        value={activeSession.batchCode || activeSession.sessionCode}
                                                        height={46}
                                                    />
                                                </div>
                                            )}
                                            <StatusPill tone={getStatusTone(activeSession.requestStatus)}>
                                                {getStatusMeta(activeSession.requestStatus).label}
                                            </StatusPill>
                                        </div>
                                    </div>

                                    <div className="handover-detail-grid">
                                        <div className="handover-kv">
                                            <span>Người bệnh</span>
                                            <strong>{activeSession.patientName} ({activeSession.patientCode})</strong>
                                        </div>
                                        <div className="handover-kv">
                                            <span>Khoa / Bác sĩ</span>
                                            <strong>
                                                {activeSession.departmentName || '—'} - {activeSession.doctorName || '—'}
                                            </strong>
                                        </div>
                                        <div className="handover-kv">
                                            <span>Nhóm máu bệnh nhân</span>
                                            <strong><BloodGroupTag value={activeSession.patientBloodType} size="sm" /></strong>
                                        </div>
                                        <div className="handover-kv">
                                            <span>Mức ưu tiên</span>
                                            <strong><UrgencyTag level={activeSession.urgencyLevel} /></strong>
                                        </div>
                                        <div className="handover-kv">
                                            <span>Tiến độ quét túi</span>
                                            <strong>
                                                {activeSession.scannedItemsCount} / {activeSession.totalItemsCount} túi
                                            </strong>
                                        </div>
                                        <div className="handover-kv">
                                            <span>Thời điểm xuất kho</span>
                                            <strong>
                                                {activeSession.dispatchedAt ? formatDateTime(activeSession.dispatchedAt) : 'Chưa chốt xuất'}
                                            </strong>
                                        </div>
                                    </div>
                                </div>

                                {activeSession.status === 'PREPARING' && (
                                    <div style={{ display: 'grid', gap: 12 }}>
                                        <BarcodeScanBox
                                            title={`Quét từng túi máu vào lô (${activeSession.scannedItemsCount}/${activeSession.totalItemsCount})`}
                                            description="Bắn barcode từng túi máu bên dưới. Hệ thống tự động đánh dấu tích xanh hoặc cảnh báo nếu quét sai túi."
                                            placeholder="Quét hoặc nhập mã barcode túi máu..."
                                            submitLabel="Xác nhận túi"
                                            loading={scanDispatchMutation.isPending}
                                            errorMessage={scanError}
                                            onClearError={() => setScanError(null)}
                                            onScan={handleScanBagIntoBatch}
                                            clearOnSuccess
                                        />
                                    </div>
                                )}

                                <Table<HandoverSessionItemDto>
                                    size="small"
                                    rowKey="allocationId"
                                    columns={batchItemColumns}
                                    dataSource={activeSession.items}
                                    pagination={false}
                                    rowClassName={(record) => (record.isScannedAtDispatch ? 'handover-row-matched' : '')}
                                />
                            </>
                        ) : (
                            bag && (
                                <>
                                    <div className="handover-bag-banner">
                                        <div className="handover-bag-banner__left">
                                            <BloodGroupTag value={bag.bloodGroup} size="lg" />
                                            <div>
                                                <div className="handover-bag-banner__label">Túi máu đang xem</div>
                                                <div className="handover-bag-banner__code">{bag.barcode}</div>
                                                <div className="handover-bag-banner__meta">
                                                    {bag.componentType} - {bag.volumeMl} ml - Hạn {formatDateTime(bag.expiredAt)}
                                                </div>
                                            </div>
                                        </div>
                                        <StatusPill tone={bag.currentStatus === 'RESERVED' ? 'primary' : 'warning'}>
                                            {bag.currentStatusLabel}
                                        </StatusPill>
                                    </div>

                                    {matchedReservedRequest ? (
                                        <Alert
                                            type="info"
                                            showIcon
                                            message={`Túi thuộc đơn yêu cầu ${matchedReservedRequest.requestCode} (${matchedReservedRequest.patientName})`}
                                            description={`Đơn có ${matchedReservedRequest.totalReservedBags} túi đang giữ chỗ. Bấm 'Mở lô xuất kho cho phiếu này' để bắt đầu quét từng túi đóng thùng.`}
                                        />
                                    ) : (
                                        <Alert
                                            type="warning"
                                            showIcon
                                            message="Túi máu chưa gắn với đơn giữ chỗ sẵn sàng mở lô"
                                            description={`Trạng thái hiện tại: ${bag.currentStatusLabel} (${bag.currentStatus}).`}
                                        />
                                    )}
                                </>
                            )
                        )}

                        {actionError && (
                            <Alert
                                type="error"
                                showIcon
                                closable
                                onClose={() => setActionError(null)}
                                message="Thao tác lô bàn giao thất bại"
                                description={actionError}
                            />
                        )}

                        <div className="handover-footer-actions">
                            <Button
                                icon={<ArrowLeftOutlined />}
                                onClick={() => navigate('/coordination/handover')}
                                disabled={
                                    openBatchMutation.isPending ||
                                    dispatchBatchMutation.isPending ||
                                    cancelSessionMutation.isPending
                                }
                            >
                                Quay lại danh sách bàn giao
                            </Button>

                            {canOpenBatchForBag && (
                                <Button
                                    type="primary"
                                    size="large"
                                    icon={<QrcodeOutlined />}
                                    loading={openBatchMutation.isPending}
                                    disabled={!canApprove}
                                    onClick={() => void handleOpenBatchForRequest()}
                                >
                                    Mở lô xuất kho cho phiếu này
                                </Button>
                            )}

                            {activeSession?.status === 'PREPARING' && (
                                <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap' }}>
                                    <Button
                                        danger
                                        icon={<CloseCircleOutlined />}
                                        disabled={!canApprove || cancelSessionMutation.isPending}
                                        onClick={() => {
                                            setCancelModalOpen(true)
                                            setCancelReason('')
                                        }}
                                    >
                                        Hủy lô
                                    </Button>
                                    <Button
                                        type="primary"
                                        size="large"
                                        icon={<CheckCircleOutlined />}
                                        loading={dispatchBatchMutation.isPending}
                                        disabled={!canApprove || !allBagsScanned}
                                        onClick={() => void handleDispatchBatch()}
                                    >
                                        Chốt xuất kho & Tạo mã lô ({activeSession.scannedItemsCount}/{activeSession.totalItemsCount})
                                    </Button>
                                </div>
                            )}

                            {activeSession && (activeSession.status === 'DISPATCHED' || activeSession.status === 'RECEIVED') && (
                                <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap' }}>
                                    <Button
                                        type="primary"
                                        icon={<PrinterOutlined />}
                                        onClick={() => setSlipModalBatch(activeSession)}
                                    >
                                        Xem & In phiếu mã lô
                                    </Button>
                                    {activeSession.status === 'DISPATCHED' && (
                                        <Button
                                            danger
                                            icon={<CloseCircleOutlined />}
                                            disabled={!canApprove || cancelSessionMutation.isPending}
                                            onClick={() => {
                                                setCancelModalOpen(true)
                                                setCancelReason('')
                                            }}
                                        >
                                            Hủy phiên sớm
                                        </Button>
                                    )}
                                </div>
                            )}
                        </div>
                    </>
                )}
            </section>

            <Modal
                title={activeSession ? `Hủy lô bàn giao ${activeSession.batchCode || activeSession.sessionCode}` : 'Hủy lô bàn giao'}
                open={cancelModalOpen}
                onCancel={() => {
                    if (!cancelSessionMutation.isPending) setCancelModalOpen(false)
                }}
                onOk={() => void handleCancelSession()}
                okText="Xác nhận hủy"
                cancelText="Đóng"
                okButtonProps={{ danger: true, loading: cancelSessionMutation.isPending }}
            >
                <Input.TextArea
                    rows={3}
                    maxLength={255}
                    showCount
                    placeholder="Nhập lý do hủy lô bàn giao (không bắt buộc)..."
                    value={cancelReason}
                    onChange={(e) => setCancelReason(e.target.value)}
                />
            </Modal>

            <Modal
                title={`Phiếu giao nhận Lô máu ${slipModalBatch?.batchCode || slipModalBatch?.sessionCode || ''}`}
                open={Boolean(slipModalBatch)}
                width={680}
                onCancel={() => setSlipModalBatch(null)}
                footer={[
                    <Button key="close" onClick={() => setSlipModalBatch(null)}>
                        Đóng
                    </Button>,
                    <Button
                        key="print"
                        type="primary"
                        icon={<PrinterOutlined />}
                        onClick={() => slipModalBatch && handlePrintBatchSlip(slipModalBatch)}
                    >
                        In phiếu giao nhận
                    </Button>,
                ]}
            >
                {slipModalBatch && (
                    <div style={{ display: 'grid', gap: 16 }}>
                        <div style={{ textAlign: 'center', padding: 16, border: '1px dashed var(--c-border)', borderRadius: 10 }}>
                            <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)', marginBottom: 6 }}>
                                MÃ BARCODE LÔ CẤP PHÁT (DÁN LÊN THÙNG LẠNH)
                            </div>
                            <div style={{ maxWidth: 320, margin: '0 auto' }}>
                                <BarcodeSvg value={slipModalBatch.batchCode || slipModalBatch.sessionCode} height={70} />
                            </div>
                            <div className="handover-code-mono" style={{ fontSize: 18, marginTop: 6 }}>
                                {slipModalBatch.batchCode || slipModalBatch.sessionCode}
                            </div>
                        </div>

                        <div className="handover-detail-grid">
                            <div className="handover-kv">
                                <span>Phiếu yêu cầu</span>
                                <strong>{slipModalBatch.requestCode}</strong>
                            </div>
                            <div className="handover-kv">
                                <span>Người bệnh</span>
                                <strong>
                                    {slipModalBatch.patientName} ({slipModalBatch.patientCode})
                                </strong>
                            </div>
                            <div className="handover-kv">
                                <span>Khoa / Bác sĩ</span>
                                <strong>
                                    {slipModalBatch.departmentName || '—'} - {slipModalBatch.doctorName || '—'}
                                </strong>
                            </div>
                            <div className="handover-kv">
                                <span>Thời điểm chốt xuất</span>
                                <strong>{formatDateTime(slipModalBatch.dispatchedAt || slipModalBatch.createdAt)}</strong>
                            </div>
                        </div>

                        <Table<HandoverSessionItemDto>
                            size="small"
                            rowKey="allocationId"
                            pagination={false}
                            dataSource={slipModalBatch.items}
                            columns={[
                                {
                                    title: 'MÃ TÚI',
                                    dataIndex: 'barcode',
                                    render: (val: string) => <span className="handover-code-mono">{val}</span>,
                                },
                                {
                                    title: 'NHÓM',
                                    dataIndex: 'bloodType',
                                    align: 'center',
                                    render: (bt: string) => <BloodGroupTag value={bt} size="sm" />,
                                },
                                {
                                    title: 'CHẾ PHẨM',
                                    render: (_, r) => `${r.componentName} (${r.volumeMl} ml)`,
                                },
                                {
                                    title: 'HSD',
                                    dataIndex: 'expiredAt',
                                    render: (v: string) => formatDateTime(v),
                                },
                            ]}
                        />
                    </div>
                )}
            </Modal>
        </PageContainer>
    )
}
