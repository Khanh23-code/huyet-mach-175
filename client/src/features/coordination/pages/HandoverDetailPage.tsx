import { useEffect, useMemo, useState } from 'react'
import { Alert, App, Button, Result, Spin } from 'antd'
import {
    ArrowLeftOutlined,
    CheckCircleOutlined,
    CloseCircleOutlined,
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
import { computeRemainingSeconds } from '@/shared/formatters/date'
import { playScanBeep } from '@/shared/utils/scanSound'
import { BarcodeScanBox, PageContainer, PageHeader, StatusPill } from '@/shared/components'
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
import type { HandoverSessionDto } from '../types'
import BatchSlipModal from '../components/handover/BatchSlipModal'
import CancelHandoverSessionModal from '../components/handover/CancelHandoverSessionModal'
import HandoverBagPreviewCard from '../components/handover/HandoverBagPreviewCard'
import HandoverBatchItemsTable from '../components/handover/HandoverBatchItemsTable'
import HandoverRoleBar from '../components/handover/HandoverRoleBar'
import HandoverSessionSummaryCard from '../components/handover/HandoverSessionSummaryCard'
import { getSessionStatusBadge } from '../components/handover/handoverConstants'
import '@/shared/styles/HandoverLayout.css'

interface LocationState {
    scannedBag?: BagScan
    session?: HandoverSessionDto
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

    const sessionBadge = activeSession ? getSessionStatusBadge(activeSession.status) : null
    const remainingSeconds =
        activeSession && activeSession.status === 'DISPATCHED'
            ? computeRemainingSeconds(activeSession.expiresAt, nowMs)
            : 0
    const allBagsScanned = Boolean(
        activeSession && activeSession.totalItemsCount > 0 && activeSession.scannedItemsCount >= activeSession.totalItemsCount,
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
                <HandoverRoleBar displayName={displayName} roleLabel={roleLabel} />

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
                                <HandoverSessionSummaryCard
                                    session={activeSession}
                                    remainingSeconds={remainingSeconds}
                                />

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

                                <HandoverBatchItemsTable items={activeSession.items} showExpiryInComponent={false} />
                            </>
                        ) : (
                            bag && (
                                <HandoverBagPreviewCard
                                    bag={bag}
                                    matchedReservedRequest={matchedReservedRequest}
                                />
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
                                        Chốt xuất kho &amp; Tạo mã lô ({activeSession.scannedItemsCount}/{activeSession.totalItemsCount})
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
                                        Xem &amp; In phiếu mã lô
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

            <CancelHandoverSessionModal
                session={cancelModalOpen ? activeSession : null}
                reason={cancelReason}
                loading={cancelSessionMutation.isPending}
                onReasonChange={setCancelReason}
                onConfirm={() => void handleCancelSession()}
                onCancel={() => {
                    setCancelModalOpen(false)
                    setCancelReason('')
                }}
            />

            <BatchSlipModal
                batch={slipModalBatch}
                onClose={() => setSlipModalBatch(null)}
            />
        </PageContainer>
    )
}
