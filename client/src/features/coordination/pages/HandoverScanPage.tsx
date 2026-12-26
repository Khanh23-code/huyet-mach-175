import { useCallback, useEffect, useMemo, useState } from 'react'
import { App, Badge, Button, Tabs } from 'antd'
import { ReloadOutlined } from '@ant-design/icons'
import { useNavigate } from 'react-router-dom'
import { useCurrentUser } from '@/features/auth/useCurrentUser'
import { usePermission } from '@/features/auth/usePermission'
import { PERMISSIONS } from '@/config/permissions'
import { stockApi } from '@/features/inventory/stockApi'
import { bloodGroupParams } from '@/features/inventory/stockFormat'
import { parseApiError } from '@/services/apiError'
import { playScanBeep } from '@/shared/utils/scanSound'
import { BarcodeScanBox, PageContainer, PageHeader, StatusPill } from '@/shared/components'
import {
    useCancelHandoverSession,
    useDispatchHandoverBatch,
    useIssuedHandoverBags,
    useOpenHandoverBatch,
    usePendingHandoverSessions,
    useReservedHandoverRequests,
    useScanBagForDispatch,
} from '../hooks'
import type {
    HandoverSessionDto,
    IssuedHandoverBagDto,
    ReservedHandoverBagDto,
    ReservedHandoverRequestDto,
} from '../types'
import ActivePreparingBatchPanel from '../components/handover/ActivePreparingBatchPanel'
import BatchSlipModal from '../components/handover/BatchSlipModal'
import CancelHandoverSessionModal from '../components/handover/CancelHandoverSessionModal'
import HandedOverTab from '../components/handover/HandedOverTab'
import HandoverRoleBar from '../components/handover/HandoverRoleBar'
import IssuedBagDetailDrawer from '../components/handover/IssuedBagDetailDrawer'
import PendingSessionsTab from '../components/handover/PendingSessionsTab'
import ReservedRequestsTab from '../components/handover/ReservedRequestsTab'
import '@/shared/styles/HandoverLayout.css'

export default function HandoverScanPage() {
    const { message } = App.useApp()
    const navigate = useNavigate()
    const { displayName, roleLabel } = useCurrentUser()
    const { can } = usePermission()
    const canScanBag = can(PERMISSIONS.INVENTORY_VIEW)
    const canApprove = can(PERMISSIONS.BLOOD_REQUEST_APPROVE)

    const [looking, setLooking] = useState(false)
    const [errorMsg, setErrorMsg] = useState<string | null>(null)
    const [activeTab, setActiveTab] = useState<'reserved' | 'sessions' | 'handed-over'>('reserved')
    const [nowMs, setNowMs] = useState(() => Date.now())

    const [activePreparingId, setActivePreparingId] = useState<string | null>(null)
    const [slipModalBatch, setSlipModalBatch] = useState<HandoverSessionDto | null>(null)
    const [cancelTargetSession, setCancelTargetSession] = useState<HandoverSessionDto | null>(null)
    const [cancelReason, setCancelReason] = useState('')
    const [detailBag, setDetailBag] = useState<IssuedHandoverBagDto | null>(null)

    const [reservedSearch, setReservedSearch] = useState('')
    const [reservedUrgency, setReservedUrgency] = useState('ALL')
    const [selectedRequestFilterId, setSelectedRequestFilterId] = useState<string>('ALL')

    const [handedSearch, setHandedSearch] = useState('')
    const [handedStatus, setHandedStatus] = useState<'ISSUED' | 'TRANSFUSED'>('ISSUED')
    const [handedBloodGroup, setHandedBloodGroup] = useState('ALL')
    const [handedComponent, setHandedComponent] = useState('ALL')
    const [handedPage, setHandedPage] = useState(1)

    const openBatchMutation = useOpenHandoverBatch()
    const scanDispatchMutation = useScanBagForDispatch()
    const dispatchBatchMutation = useDispatchHandoverBatch()
    const cancelSessionMutation = useCancelHandoverSession()

    const reservedRequestsQuery = useReservedHandoverRequests({
        search: reservedSearch.trim() || undefined,
        urgencyLevel: reservedUrgency === 'ALL' ? undefined : reservedUrgency,
    })

    const allReservedRequests = useMemo(
        () => reservedRequestsQuery.data ?? [],
        [reservedRequestsQuery.data],
    )

    const filteredRequests = useMemo(() => {
        if (selectedRequestFilterId === 'ALL') return allReservedRequests
        return allReservedRequests.filter((r) => r.requestId === selectedRequestFilterId)
    }, [allReservedRequests, selectedRequestFilterId])

    const reservedBagLookup = useMemo(() => {
        const map = new Map<string, { request: ReservedHandoverRequestDto; bag: ReservedHandoverBagDto }>()
        for (const req of allReservedRequests) {
            for (const bag of req.bags) {
                map.set(bag.barcode.trim().toLowerCase(), { request: req, bag })
            }
        }
        return map
    }, [allReservedRequests])

    const pendingSessionsQuery = usePendingHandoverSessions(undefined, {
        refetchInterval: activeTab === 'sessions' ? 5000 : 15000,
    })
    const pendingSessions = useMemo(
        () => pendingSessionsQuery.data ?? [],
        [pendingSessionsQuery.data],
    )

    const preparingSessions = useMemo(
        () => pendingSessions.filter((s) => s.status === 'PREPARING'),
        [pendingSessions],
    )

    const activePreparingBatch = useMemo(() => {
        if (activePreparingId) {
            const match = preparingSessions.find((s) => s.handoverSessionId === activePreparingId)
            if (match) return match
        }
        return preparingSessions[0] ?? null
    }, [activePreparingId, preparingSessions])

    useEffect(() => {
        if (pendingSessions.length === 0 && activeTab !== 'reserved') return
        const timer = window.setInterval(() => {
            setNowMs(Date.now())
        }, 1000)
        return () => window.clearInterval(timer)
    }, [pendingSessions.length, activeTab])

    const pendingBagSessionMap = useMemo(() => {
        const map = new Map<string, HandoverSessionDto>()
        for (const session of pendingSessions) {
            for (const item of session.items) {
                map.set(item.barcode.trim().toLowerCase(), session)
            }
        }
        return map
    }, [pendingSessions])

    const handedQuery = useIssuedHandoverBags({
        status: handedStatus,
        search: handedSearch.trim() || undefined,
        componentType: handedComponent === 'ALL' ? undefined : handedComponent,
        ...bloodGroupParams(handedBloodGroup),
        pageNumber: handedPage,
        pageSize: 10,
    })

    const handleCopyBarcode = useCallback(
        async (barcode: string) => {
            try {
                await navigator.clipboard.writeText(barcode)
                message.success(`Đã sao chép mã ${barcode}`)
            } catch {
                message.info(`Mã barcode: ${barcode}`)
            }
        },
        [message],
    )

    const handleOpenRequestBatch = useCallback(
        async (req: ReservedHandoverRequestDto) => {
            if (!canApprove || openBatchMutation.isPending) return
            setErrorMsg(null)
            try {
                const session = await openBatchMutation.mutateAsync({ requestId: req.requestId })
                setActivePreparingId(session.handoverSessionId)
                playScanBeep('success')
                message.success(
                    `Đã mở lô xuất kho ${session.batchCode} cho đơn ${req.requestCode} (${session.totalItemsCount} túi). Quét từng túi để đóng thùng!`,
                )
            } catch (err) {
                playScanBeep('error')
                const msg = parseApiError(err).message
                setErrorMsg(msg)
                message.error(msg)
            }
        },
        [canApprove, message, openBatchMutation],
    )

    const handleScan = useCallback(
        async (rawBarcode: string) => {
            const barcode = rawBarcode.trim()
            if (!barcode) return

            if (/^LOT-HO-/i.test(barcode)) {
                navigate(`/coordination/handover/${encodeURIComponent(barcode)}`)
                return
            }

            if (activePreparingBatch) {
                setErrorMsg(null)
                try {
                    const updated = await scanDispatchMutation.mutateAsync({
                        sessionId: activePreparingBatch.handoverSessionId,
                        data: { bagCode: barcode },
                    })
                    playScanBeep('success')
                    message.success(
                        `Đã xác nhận túi ${barcode} vào lô ${updated.batchCode} (${updated.scannedItemsCount}/${updated.totalItemsCount})`,
                    )
                } catch (err) {
                    playScanBeep('error')
                    const msg = parseApiError(err).message
                    setErrorMsg(msg)
                    message.error(msg)
                }
                return
            }

            const normalized = barcode.toLowerCase()
            const existingSession = pendingBagSessionMap.get(normalized)
            if (existingSession) {
                if (existingSession.status === 'PREPARING') {
                    setActivePreparingId(existingSession.handoverSessionId)
                    setErrorMsg(null)
                    try {
                        const updated = await scanDispatchMutation.mutateAsync({
                            sessionId: existingSession.handoverSessionId,
                            data: { bagCode: barcode },
                        })
                        playScanBeep('success')
                        message.success(
                            `Đã xác nhận túi ${barcode} vào lô ${updated.batchCode} (${updated.scannedItemsCount}/${updated.totalItemsCount})`,
                        )
                    } catch (err) {
                        playScanBeep('error')
                        const msg = parseApiError(err).message
                        setErrorMsg(msg)
                        message.error(msg)
                    }
                    return
                }
                navigate(
                    `/coordination/handover/${encodeURIComponent(existingSession.batchCode || barcode)}?sessionId=${existingSession.handoverSessionId}`,
                )
                return
            }

            const matchedEntry = reservedBagLookup.get(normalized)
            if (matchedEntry) {
                if (matchedEntry.bag.isExpired) {
                    playScanBeep('error')
                    const msg = `Túi máu ${matchedEntry.bag.barcode} đã hết hạn sử dụng, không thể xuất kho.`
                    setErrorMsg(msg)
                    message.error(msg)
                    return
                }
                if (!canApprove) {
                    const msg = 'Tài khoản của bạn chưa có quyền mở lô bàn giao.'
                    setErrorMsg(msg)
                    message.error(msg)
                    return
                }
                setErrorMsg(null)
                try {
                    const opened = await openBatchMutation.mutateAsync({
                        requestId: matchedEntry.request.requestId,
                    })
                    setActivePreparingId(opened.handoverSessionId)
                    const updated = await scanDispatchMutation.mutateAsync({
                        sessionId: opened.handoverSessionId,
                        data: { bagCode: matchedEntry.bag.barcode },
                    })
                    playScanBeep('success')
                    message.success(
                        `Đã mở lô ${updated.batchCode} và xác nhận túi ${matchedEntry.bag.barcode} (${updated.scannedItemsCount}/${updated.totalItemsCount})`,
                    )
                } catch (err) {
                    playScanBeep('error')
                    const msg = parseApiError(err).message
                    setErrorMsg(msg)
                    message.error(msg)
                }
                return
            }

            if (!canScanBag) {
                playScanBeep('error')
                const msg = 'Không tìm thấy túi trong danh sách giữ chỗ và tài khoản chưa có quyền tra cứu kho.'
                setErrorMsg(msg)
                message.error(msg)
                return
            }

            setLooking(true)
            setErrorMsg(null)
            try {
                const bag = await stockApi.scan(barcode)
                playScanBeep('error')
                if (bag.isDiscarded || bag.currentStatus === 'DISCARDED') {
                    const msg = `Túi máu ${bag.barcode} đã tiêu hủy (${bag.currentStatusLabel}), không thể xuất kho.`
                    setErrorMsg(msg)
                    message.error(msg)
                } else if (bag.isLocked || bag.currentStatus === 'LOCKED') {
                    const msg = `Túi máu ${bag.barcode} đang bị phong tỏa (${bag.currentStatusLabel}), không thể xuất kho.`
                    setErrorMsg(msg)
                    message.error(msg)
                } else if (bag.isExpired || new Date(bag.expiredAt).getTime() <= Date.now()) {
                    const msg = `Túi máu ${bag.barcode} đã hết hạn sử dụng, không thể xuất kho.`
                    setErrorMsg(msg)
                    message.error(msg)
                } else if (bag.currentStatus === 'ISSUED') {
                    const msg = `Túi máu ${bag.barcode} đã xuất kho trước đó.`
                    setErrorMsg(msg)
                    message.warning(msg)
                } else {
                    const msg = `Túi máu ${bag.barcode} đang ở trạng thái "${bag.currentStatusLabel}", chưa được phân bổ giữ chỗ cho phiếu lĩnh.`
                    setErrorMsg(msg)
                    message.error(msg)
                }
            } catch (err) {
                playScanBeep('error')
                const msg = parseApiError(err).message
                setErrorMsg(msg)
                message.error(msg)
            } finally {
                setLooking(false)
            }
        },
        [
            activePreparingBatch,
            canApprove,
            canScanBag,
            message,
            navigate,
            openBatchMutation,
            pendingBagSessionMap,
            reservedBagLookup,
            scanDispatchMutation,
        ],
    )

    const handleDispatchActiveBatch = async (partialReason?: string) => {
        if (!activePreparingBatch || !canApprove || dispatchBatchMutation.isPending) return
        setErrorMsg(null)
        try {
            const dispatched = await dispatchBatchMutation.mutateAsync({
                sessionId: activePreparingBatch.handoverSessionId,
                data: partialReason
                    ? { allowPartialDispatch: true, partialDispatchReason: partialReason }
                    : undefined,
            })
            playScanBeep('success')
            setActivePreparingId(null)
            setSlipModalBatch(dispatched)
            setActiveTab('sessions')
            message.success(`Đã chốt xuất kho & tạo mã lô ${dispatched.batchCode}!`)
        } catch (err) {
            playScanBeep('error')
            const msg = parseApiError(err).message
            setErrorMsg(msg)
            message.error(msg)
        }
    }

    const handleConfirmCancelSession = async () => {
        if (!cancelTargetSession || cancelSessionMutation.isPending) return
        try {
            const res = await cancelSessionMutation.mutateAsync({
                sessionId: cancelTargetSession.handoverSessionId,
                data: cancelReason.trim() ? { cancelReason: cancelReason.trim() } : undefined,
            })
            if (activePreparingId === cancelTargetSession.handoverSessionId) {
                setActivePreparingId(null)
            }
            message.success(`Đã hủy lô ${res.batchCode || res.sessionCode}. Toàn bộ túi máu giữ nguyên trạng thái giữ chỗ.`)
            setCancelTargetSession(null)
            setCancelReason('')
        } catch (err) {
            message.error(parseApiError(err).message)
        }
    }

    const handleRefreshLists = () => {
        setNowMs(Date.now())
        void reservedRequestsQuery.refetch()
        void pendingSessionsQuery.refetch()
        void handedQuery.refetch()
    }

    const handleResumePreparingSession = useCallback((sessionId: string) => {
        setActivePreparingId(sessionId)
        window.scrollTo({ top: 0, behavior: 'smooth' })
    }, [])

    const handleRequestCancelSession = useCallback((session: HandoverSessionDto) => {
        setCancelTargetSession(session)
        setCancelReason('')
    }, [])

    const totalReservedBagsCount = useMemo(
        () => filteredRequests.reduce((sum, r) => sum + r.totalReservedBags, 0),
        [filteredRequests],
    )
    const handedTotal = handedQuery.data?.totalCount ?? 0

    return (
        <PageContainer className="handover-page">
            <PageHeader
                breadcrumb={[
                    { title: 'Điều phối Kho máu', path: '/coordination/queue' },
                    { title: 'Bàn giao cấp phát máu' },
                ]}
                title="Xuất kho & Đóng Lô Cấp phát"
                subtitle="Mở lô cho phiếu lĩnh, quét barcode từng túi vào lô, sau đó chốt xuất kho để sinh 1 mã barcode lô duy nhất cho Lâm sàng nhận."
                extra={
                    <StatusPill tone={pendingSessions.length > 0 ? 'warning' : totalReservedBagsCount > 0 ? 'info' : 'neutral'}>
                        {pendingSessions.length > 0
                            ? `${pendingSessions.length} lô đang hoạt động`
                            : totalReservedBagsCount > 0
                              ? `${filteredRequests.length} đơn (${totalReservedBagsCount} túi giữ chỗ)`
                              : 'Sẵn sàng xuất kho'}
                    </StatusPill>
                }
            />

            <section className="handover-card">
                <HandoverRoleBar displayName={displayName} roleLabel={roleLabel} />

                <div className="handover-scan-grid">
                    <BarcodeScanBox
                        title={
                            activePreparingBatch
                                ? `Quét từng túi vào lô ${activePreparingBatch.batchCode} (${activePreparingBatch.scannedItemsCount}/${activePreparingBatch.totalItemsCount})`
                                : 'Quét barcode túi máu để mở lô xuất kho (Bước 1)'
                        }
                        description={
                            activePreparingBatch
                                ? `Đang đóng gói cho đơn ${activePreparingBatch.requestCode} — NB ${activePreparingBatch.patientName}. Bắn liên tiếp từng túi trong danh sách bên dưới.`
                                : 'Quét barcode túi máu đang giữ chỗ của phiếu lĩnh (hoặc bấm "Mở lô xuất" ở bảng dưới) để bắt đầu quét đóng lô.'
                        }
                        placeholder={
                            activePreparingBatch
                                ? 'Quét barcode túi máu trong phiếu...'
                                : 'Quét mã túi máu giữ chỗ hoặc mã lô LOT-HO-...'
                        }
                        submitLabel={activePreparingBatch ? 'Quét vào lô' : 'Mở / Tra cứu'}
                        loading={looking || openBatchMutation.isPending || scanDispatchMutation.isPending}
                        errorMessage={errorMsg}
                        onClearError={() => setErrorMsg(null)}
                        onScan={handleScan}
                        clearOnSuccess
                    />

                    <aside className="handover-info-aside">
                        <div className="handover-info-aside__title">
                            <span className="handover-info-aside__num">1</span>
                            <span>Quy trình Lô máu (Batch/Lot)</span>
                        </div>
                        <p>
                            <strong>Bước 1 — BBNK quét từng túi:</strong> Mở lô theo phiếu lĩnh, bắn barcode từng túi máu lấy từ tủ bảo quản vào thùng. Túi khớp sẽ tích xanh ngay lập tức.
                        </p>
                        <p>
                            <strong>Bước 2 — Chốt xuất &amp; In mã lô:</strong> Quét đủ túi thì bấm <strong>Chốt xuất kho &amp; Tạo mã lô</strong> để sinh barcode lô (<code>LOT-HO-...</code>) dán lên thùng. Lâm sàng chỉ quét 1 lần mã lô để nhận cả lô.
                        </p>
                    </aside>
                </div>

                {activePreparingBatch && (
                    <ActivePreparingBatchPanel
                        batch={activePreparingBatch}
                        canApprove={canApprove}
                        dispatchPending={dispatchBatchMutation.isPending}
                        cancelPending={cancelSessionMutation.isPending}
                        onRequestCancel={handleRequestCancelSession}
                        onDispatch={() => void handleDispatchActiveBatch()}
                        onPartialDispatch={(reason) => void handleDispatchActiveBatch(reason)}
                    />
                )}
            </section>

            <section className="handover-card">
                <Tabs
                    activeKey={activeTab}
                    onChange={(k) => setActiveTab(k as 'reserved' | 'sessions' | 'handed-over')}
                    tabBarExtraContent={
                        <Button
                            icon={
                                <ReloadOutlined
                                    spin={
                                        reservedRequestsQuery.isFetching ||
                                        pendingSessionsQuery.isFetching ||
                                        handedQuery.isFetching
                                    }
                                />
                            }
                            onClick={handleRefreshLists}
                        >
                            Làm mới danh sách
                        </Button>
                    }
                    items={[
                        {
                            key: 'reserved',
                            label: (
                                <span className="handover-tab-label">
                                    <span>Đơn yêu cầu giữ chỗ chờ xuất lô</span>
                                    <Badge count={totalReservedBagsCount} showZero color="var(--c-primary)" />
                                </span>
                            ),
                            children: (
                                <ReservedRequestsTab
                                    canApprove={canApprove}
                                    loading={reservedRequestsQuery.isLoading || reservedRequestsQuery.isFetching}
                                    allRequests={allReservedRequests}
                                    filteredRequests={filteredRequests}
                                    pendingSessions={pendingSessions}
                                    pendingBagSessionMap={pendingBagSessionMap}
                                    search={reservedSearch}
                                    urgency={reservedUrgency}
                                    selectedRequestFilterId={selectedRequestFilterId}
                                    openBatchPending={openBatchMutation.isPending}
                                    nowMs={nowMs}
                                    onSearchChange={setReservedSearch}
                                    onUrgencyChange={setReservedUrgency}
                                    onRequestFilterChange={setSelectedRequestFilterId}
                                    onOpenRequestBatch={(req) => void handleOpenRequestBatch(req)}
                                    onResumePreparingSession={handleResumePreparingSession}
                                    onNavigateToDetail={navigate}
                                    onCopyBarcode={(b) => void handleCopyBarcode(b)}
                                />
                            ),
                        },
                        {
                            key: 'sessions',
                            label: (
                                <span className="handover-tab-label">
                                    <span>Lô đang đóng &amp; chờ Lâm sàng nhận</span>
                                    <Badge count={pendingSessions.length} showZero color="var(--c-warning)" />
                                </span>
                            ),
                            children: (
                                <PendingSessionsTab
                                    sessions={pendingSessions}
                                    loading={pendingSessionsQuery.isLoading}
                                    canApprove={canApprove}
                                    displayName={displayName}
                                    nowMs={nowMs}
                                    onResumePreparingSession={handleResumePreparingSession}
                                    onOpenSlipModal={setSlipModalBatch}
                                    onNavigateToDetail={navigate}
                                    onRequestCancelSession={handleRequestCancelSession}
                                />
                            ),
                        },
                        {
                            key: 'handed-over',
                            label: (
                                <span className="handover-tab-label">
                                    <span>Danh sách đã bàn giao</span>
                                    <Badge count={handedTotal} showZero color="var(--c-purple)" />
                                </span>
                            ),
                            children: (
                                <HandedOverTab
                                    canApprove={canApprove}
                                    loading={handedQuery.isLoading || handedQuery.isFetching}
                                    items={handedQuery.data?.items ?? []}
                                    totalCount={handedTotal}
                                    page={handedPage}
                                    search={handedSearch}
                                    status={handedStatus}
                                    bloodGroup={handedBloodGroup}
                                    component={handedComponent}
                                    onSearchChange={(val) => {
                                        setHandedSearch(val)
                                        setHandedPage(1)
                                    }}
                                    onStatusChange={(val) => {
                                        setHandedStatus(val)
                                        setHandedPage(1)
                                    }}
                                    onBloodGroupChange={(val) => {
                                        setHandedBloodGroup(val)
                                        setHandedPage(1)
                                    }}
                                    onComponentChange={(val) => {
                                        setHandedComponent(val)
                                        setHandedPage(1)
                                    }}
                                    onPageChange={setHandedPage}
                                    onCopyBarcode={(b) => void handleCopyBarcode(b)}
                                    onOpenDetailDrawer={setDetailBag}
                                />
                            ),
                        },
                    ]}
                />
            </section>

            <CancelHandoverSessionModal
                session={cancelTargetSession}
                reason={cancelReason}
                loading={cancelSessionMutation.isPending}
                onReasonChange={setCancelReason}
                onConfirm={() => void handleConfirmCancelSession()}
                onCancel={() => {
                    setCancelTargetSession(null)
                    setCancelReason('')
                }}
            />

            <BatchSlipModal
                batch={slipModalBatch}
                onClose={() => setSlipModalBatch(null)}
            />

            <IssuedBagDetailDrawer
                bag={detailBag}
                onClose={() => setDetailBag(null)}
            />
        </PageContainer>
    )
}
