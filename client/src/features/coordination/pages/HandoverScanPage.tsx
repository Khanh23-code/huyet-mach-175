import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import {
    Alert,
    App,
    Badge,
    Button,
    Drawer,
    Empty,
    Input,
    Modal,
    Select,
    Spin,
    Table,
    Tabs,
    Tooltip,
} from 'antd'
import type { ColumnsType } from 'antd/es/table'
import {
    CheckCircleOutlined,
    ClockCircleOutlined,
    CloseCircleOutlined,
    CopyOutlined,
    EyeOutlined,
    InboxOutlined,
    PrinterOutlined,
    QrcodeOutlined,
    ReloadOutlined,
    RightOutlined,
    SearchOutlined,
} from '@ant-design/icons'
import { useNavigate } from 'react-router-dom'
import { useCurrentUser } from '@/features/auth/useCurrentUser'
import { usePermission } from '@/features/auth/usePermission'
import { PERMISSIONS } from '@/config/permissions'
import { stockApi } from '@/features/inventory/stockApi'
import { useBags, useRecentLogs } from '@/features/inventory/stockHooks'
import { BLOOD_GROUPS, bloodGroupParams } from '@/features/inventory/stockFormat'
import { BagStatusTag } from '@/features/inventory/components/StockBadges'
import type { BagScan, BloodBag, StatusLog } from '@/features/inventory/stockTypes'
import { getStatusMeta, getStatusTone } from '@/features/clinical/format'
import { parseApiError } from '@/services/apiError'
import { computeRemainingSeconds, formatCountdown, formatDateTime } from '@/shared/formatters/date'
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
    useOpenHandoverBatch,
    usePendingHandoverSessions,
    useReservedHandoverRequests,
    useScanBagForDispatch,
} from '../hooks'
import type {
    HandoverSessionDto,
    HandoverSessionItemDto,
    ReservedHandoverBagDto,
    ReservedHandoverRequestDto,
} from '../types'
import '@/shared/styles/HandoverLayout.css'

const COMPONENT_OPTIONS = [
    { value: 'ALL', label: 'Tất cả chế phẩm' },
    { value: 'PRBC', label: 'Hồng cầu lắng (PRBC)' },
    { value: 'PLT', label: 'Khối tiểu cầu (PLT)' },
    { value: 'FFP', label: 'Huyết tương (FFP)' },
    { value: 'WB', label: 'Máu toàn phần (WB)' },
]

const BLOOD_GROUP_OPTIONS = [
    { value: 'ALL', label: 'Tất cả nhóm máu' },
    ...BLOOD_GROUPS.map((g) => ({ value: g, label: g })),
]

const URGENCY_FILTER_OPTIONS = [
    { value: 'ALL', label: 'Tất cả mức khẩn' },
    { value: 'EMERGENCY', label: 'Cấp cứu' },
    { value: 'URGENT', label: 'Khẩn' },
    { value: 'ROUTINE', label: 'Thường quy' },
]

const HANDED_OVER_STATUS_OPTIONS = [
    { value: 'ISSUED', label: 'Đã xuất kho bàn giao' },
    { value: 'TRANSFUSED', label: 'Đã truyền cho người bệnh' },
]

function extractRequestCodeFromNotes(notes?: string | null): string | null {
    if (!notes) return null
    const match = notes.match(/\bYC-[A-Z0-9-]+\b/i)
    return match ? match[0].toUpperCase() : null
}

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

    const [reservedSearch, setReservedSearch] = useState('')
    const [reservedUrgency, setReservedUrgency] = useState('ALL')
    const [selectedRequestFilterId, setSelectedRequestFilterId] = useState<string>('ALL')
    const [mountedExpandedKeys, setMountedExpandedKeys] = useState<string[]>([])
    const [openExpandedKeys, setOpenExpandedKeys] = useState<string[]>([])
    const collapseTimersRef = useRef<Record<string, number>>({})

    useEffect(() => {
        const timers = collapseTimersRef.current
        return () => {
            Object.values(timers).forEach((id) => window.clearTimeout(id))
        }
    }, [])

    const toggleRequestRow = useCallback(
        (requestId: string) => {
            const existingTimer = collapseTimersRef.current[requestId]
            if (existingTimer) {
                window.clearTimeout(existingTimer)
                delete collapseTimersRef.current[requestId]
            }

            if (openExpandedKeys.includes(requestId)) {
                setOpenExpandedKeys((prev) => prev.filter((k) => k !== requestId))
                collapseTimersRef.current[requestId] = window.setTimeout(() => {
                    setMountedExpandedKeys((prev) => prev.filter((k) => k !== requestId))
                    delete collapseTimersRef.current[requestId]
                }, 280)
            } else {
                setMountedExpandedKeys((prev) => (prev.includes(requestId) ? prev : [...prev, requestId]))
                window.requestAnimationFrame(() => {
                    window.requestAnimationFrame(() => {
                        setOpenExpandedKeys((prev) => (prev.includes(requestId) ? prev : [...prev, requestId]))
                    })
                })
            }
        },
        [openExpandedKeys],
    )

    const [handedSearch, setHandedSearch] = useState('')
    const [handedStatus, setHandedStatus] = useState<'ISSUED' | 'TRANSFUSED'>('ISSUED')
    const [handedBloodGroup, setHandedBloodGroup] = useState('ALL')
    const [handedComponent, setHandedComponent] = useState('ALL')
    const [handedPage, setHandedPage] = useState(1)

    const [detailBag, setDetailBag] = useState<BloodBag | null>(null)
    const [detailScan, setDetailScan] = useState<BagScan | null>(null)
    const [detailLoading, setDetailLoading] = useState(false)
    const [detailError, setDetailError] = useState<string | null>(null)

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

    const requestFilterOptions = useMemo(
        () => [
            { value: 'ALL' as const, label: `Tất cả đơn yêu cầu (${allReservedRequests.length})` },
            ...allReservedRequests.map((r) => ({
                value: r.requestId,
                label: `${r.requestCode} - ${r.patientName} (${r.totalReservedBags} túi)`,
            })),
        ],
        [allReservedRequests],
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

    const handedQuery = useBags(
        {
            status: handedStatus,
            search: handedSearch.trim() || undefined,
            componentType: handedComponent === 'ALL' ? undefined : handedComponent,
            ...bloodGroupParams(handedBloodGroup),
            pageNumber: handedPage,
            pageSize: 10,
        },
        canScanBag,
    )

    const { data: recentLogsData, refetch: refetchLogs, isFetching: isLogsFetching } = useRecentLogs(100, canScanBag)

    const { reservedLogMap, issuedLogMap } = useMemo(() => {
        const resMap = new Map<string, StatusLog>()
        const issMap = new Map<string, StatusLog>()
        for (const log of recentLogsData?.items ?? []) {
            const key = log.barcode.trim().toLowerCase()
            if (log.newStatus === 'RESERVED' && !resMap.has(key)) {
                resMap.set(key, log)
            }
            if (log.newStatus === 'ISSUED' && !issMap.has(key)) {
                issMap.set(key, log)
            }
        }
        return { reservedLogMap: resMap, issuedLogMap: issMap }
    }, [recentLogsData])

    useEffect(() => {
        if (!detailBag) return
        let cancelled = false

        stockApi
            .scan(detailBag.barcode)
            .then((scanData) => {
                if (!cancelled) {
                    setDetailScan(scanData)
                    setDetailError(null)
                }
            })
            .catch((err) => {
                if (!cancelled) setDetailError(parseApiError(err).message)
            })
            .finally(() => {
                if (!cancelled) setDetailLoading(false)
            })

        return () => {
            cancelled = true
        }
    }, [detailBag])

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
                const session = await openBatchMutation.mutateAsync({
                    requestId: req.requestId,
                })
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

    const handleDispatchActiveBatch = async () => {
        if (!activePreparingBatch || !canApprove || dispatchBatchMutation.isPending) return
        setErrorMsg(null)
        try {
            const dispatched = await dispatchBatchMutation.mutateAsync({
                sessionId: activePreparingBatch.handoverSessionId,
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
        void refetchLogs()
    }

    const openDetailDrawer = useCallback((bag: BloodBag) => {
        setDetailBag(bag)
        setDetailScan(null)
        setDetailError(null)
        setDetailLoading(true)
    }, [])

    const activeBatchColumns: ColumnsType<HandoverSessionItemDto> = useMemo(
        () => [
            {
                title: 'MÃ TÚI MÁU',
                dataIndex: 'barcode',
                key: 'barcode',
                width: 190,
                render: (barcode: string) => <span className="handover-code-mono">{barcode}</span>,
            },
            {
                title: 'NHÓM MÁU',
                dataIndex: 'bloodType',
                key: 'bloodType',
                align: 'center',
                width: 95,
                render: (bt: string) => <BloodGroupTag value={bt} size="sm" />,
            },
            {
                title: 'CHẾ PHẨM / THỂ TÍCH',
                key: 'component',
                render: (_, item) => (
                    <div>
                        <div style={{ fontWeight: 600 }}>{item.componentName}</div>
                        <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                            {item.componentCode} · {item.volumeMl} ml · HSD {formatDateTime(item.expiredAt)}
                        </div>
                    </div>
                ),
            },
            {
                title: 'VỊ TRÍ LẤY TỦ',
                dataIndex: 'locationName',
                key: 'locationName',
                render: (loc?: string | null) =>
                    loc ? <StatusPill tone="info" dot={false}>{loc}</StatusPill> : '—',
            },
            {
                title: 'TRẠNG THÁI QUÉT ĐÓNG LÔ',
                key: 'scanStatus',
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
                        <div>
                            <UrgencyTag level={req.urgencyLevel} />
                        </div>
                    </div>
                ),
            },
            {
                title: 'NGƯỜI BỆNH / KHOA',
                key: 'patient',
                render: (_, req) => (
                    <div style={{ display: 'grid', gap: 2 }}>
                        <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                            <strong style={{ color: 'var(--c-text)' }}>{req.patientName}</strong>
                            <span className="text-mono" style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                                ({req.patientCode})
                            </span>
                            <BloodGroupTag value={req.patientBloodType} size="sm" />
                        </div>
                        <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                            {req.departmentName || 'Khoa điều trị'} - BS {req.doctorName || '—'}
                        </div>
                    </div>
                ),
            },
            {
                title: 'TÚI ĐANG GIỮ CHỖ',
                key: 'bagSummary',
                width: 220,
                render: (_, req) => (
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
                ),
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
                                    loading={openBatchMutation.isPending}
                                    disabled={!canApprove}
                                    onClick={() => void handleOpenRequestBatch(req)}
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
                                            setActivePreparingId(activeSessionForReq.handoverSessionId)
                                            window.scrollTo({ top: 0, behavior: 'smooth' })
                                        } else {
                                            navigate(
                                                `/coordination/handover/${encodeURIComponent(activeSessionForReq.batchCode || activeSessionForReq.sessionCode)}?sessionId=${activeSessionForReq.handoverSessionId}`,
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
        [canApprove, handleOpenRequestBatch, navigate, openBatchMutation.isPending, pendingBagSessionMap, pendingSessions],
    )

    const buildBagColumnsForRequest = useCallback(
        (): ColumnsType<ReservedHandoverBagDto> => [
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
                                onClick={() => void handleCopyBarcode(barcode)}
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
                title: 'TRẠNG THÁI LÔ',
                key: 'sessionState',
                width: 190,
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
                width: 120,
                render: (_, bag) => {
                    const activeSession = pendingBagSessionMap.get(bag.barcode.trim().toLowerCase())
                    const sessionId = activeSession?.handoverSessionId || bag.activeSessionId
                    const targetCode = activeSession?.batchCode || bag.barcode
                    return (
                        <Button
                            size="small"
                            icon={<EyeOutlined />}
                            onClick={() =>
                                navigate(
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
        [handleCopyBarcode, navigate, nowMs, pendingBagSessionMap],
    )

    const handedColumns: ColumnsType<BloodBag> = useMemo(
        () => [
            {
                title: 'MÃ TÚI MÁU',
                dataIndex: 'barcode',
                key: 'barcode',
                render: (barcode: string) => (
                    <div className="handover-code-cell">
                        <span className="handover-code-mono">{barcode}</span>
                        <Tooltip title="Sao chép mã túi máu">
                            <Button
                                type="text"
                                size="small"
                                icon={<CopyOutlined />}
                                onClick={() => void handleCopyBarcode(barcode)}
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
                width: 100,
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
                title: 'PHIẾU YÊU CẦU / GHI CHÚ',
                key: 'requestPatient',
                render: (_, row) => {
                    const key = row.barcode.trim().toLowerCase()
                    const issuedLog = issuedLogMap.get(key)
                    const reservedLog = reservedLogMap.get(key)
                    const reqCode =
                        extractRequestCodeFromNotes(issuedLog?.notes) ||
                        extractRequestCodeFromNotes(reservedLog?.notes)

                    if (reqCode || issuedLog?.notes) {
                        return (
                            <div>
                                {reqCode && <StatusPill tone="info" dot={false}>{reqCode}</StatusPill>}
                                {issuedLog?.notes && (
                                    <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-secondary)', marginTop: 2 }}>
                                        {issuedLog.notes}
                                    </div>
                                )}
                            </div>
                        )
                    }

                    return <span style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-subtle)' }}>Bấm &quot;Chi tiết&quot; để tra cứu vòng đời</span>
                },
            },
            {
                title: 'NGƯỜI & GIỜ BÀN GIAO',
                key: 'handoverMeta',
                render: (_, row) => {
                    const key = row.barcode.trim().toLowerCase()
                    const issuedLog = issuedLogMap.get(key)
                    if (!issuedLog?.performedBy && !issuedLog?.timestamp) {
                        return <span style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-subtle)' }}>—</span>
                    }
                    return (
                        <div>
                            <div style={{ fontSize: 'var(--text-sm)', fontWeight: 600, color: 'var(--c-text)' }}>
                                {issuedLog.performedBy || 'KTV BBNK'}
                            </div>
                            <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                                {issuedLog.timestamp ? formatDateTime(issuedLog.timestamp) : '—'}
                            </div>
                        </div>
                    )
                },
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
                render: (status: string) => <BagStatusTag status={status} />,
            },
            {
                title: 'TRA CỨU',
                key: 'actions',
                align: 'right',
                width: 120,
                render: (_, row) => (
                    <Button
                        size="small"
                        icon={<EyeOutlined />}
                        onClick={() => openDetailDrawer(row)}
                    >
                        Chi tiết
                    </Button>
                ),
            },
        ],
        [handleCopyBarcode, issuedLogMap, openDetailDrawer, reservedLogMap],
    )

    const totalReservedBagsCount = useMemo(
        () => filteredRequests.reduce((sum, r) => sum + r.totalReservedBags, 0),
        [filteredRequests],
    )
    const handedTotal = handedQuery.data?.totalCount ?? 0

    const detailKey = detailBag?.barcode.trim().toLowerCase() ?? ''
    const detailIssuedLog = detailKey ? issuedLogMap.get(detailKey) : undefined
    const detailReservedLog = detailKey ? reservedLogMap.get(detailKey) : undefined
    const detailReqCode =
        extractRequestCodeFromNotes(detailIssuedLog?.notes) ||
        extractRequestCodeFromNotes(detailReservedLog?.notes)

    const allActiveScanned = Boolean(
        activePreparingBatch &&
            activePreparingBatch.totalItemsCount > 0 &&
            activePreparingBatch.scannedItemsCount >= activePreparingBatch.totalItemsCount,
    )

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
                    <div className="handover-detail-box" style={{ borderColor: 'var(--c-primary)', background: 'var(--c-surface)' }}>
                        <div className="handover-detail-box__header">
                            <div>
                                <div className="handover-detail-box__eyebrow">Lô đang đóng gói (PREPARING)</div>
                                <div className="handover-detail-box__code">
                                    {activePreparingBatch.batchCode} · {activePreparingBatch.requestCode}
                                </div>
                                <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)', marginTop: 2 }}>
                                    NB: <strong>{activePreparingBatch.patientName}</strong> ({activePreparingBatch.patientCode}) ·{' '}
                                    {activePreparingBatch.departmentName || 'Khoa điều trị'} · Đã quét{' '}
                                    <strong>
                                        {activePreparingBatch.scannedItemsCount}/{activePreparingBatch.totalItemsCount}
                                    </strong>{' '}
                                    túi
                                </div>
                            </div>
                            <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
                                <StatusPill tone={allActiveScanned ? 'success' : 'primary'}>
                                    {allActiveScanned
                                        ? 'Đã quét đủ túi'
                                        : `Còn ${activePreparingBatch.totalItemsCount - activePreparingBatch.scannedItemsCount} túi chưa quét`}
                                </StatusPill>
                                <Button
                                    danger
                                    size="small"
                                    icon={<CloseCircleOutlined />}
                                    disabled={!canApprove || cancelSessionMutation.isPending}
                                    onClick={() => {
                                        setCancelTargetSession(activePreparingBatch)
                                        setCancelReason('')
                                    }}
                                >
                                    Hủy lô
                                </Button>
                                <Button
                                    type="primary"
                                    icon={<CheckCircleOutlined />}
                                    loading={dispatchBatchMutation.isPending}
                                    disabled={!canApprove || !allActiveScanned}
                                    onClick={() => void handleDispatchActiveBatch()}
                                >
                                    Chốt xuất kho &amp; Tạo mã lô
                                </Button>
                            </div>
                        </div>

                        <Table<HandoverSessionItemDto>
                            size="small"
                            rowKey="allocationId"
                            columns={activeBatchColumns}
                            dataSource={activePreparingBatch.items}
                            pagination={false}
                            rowClassName={(record) => (record.isScannedAtDispatch ? 'handover-row-matched' : '')}
                        />
                    </div>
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
                                        handedQuery.isFetching ||
                                        isLogsFetching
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
                                <div style={{ display: 'grid', gap: 14 }}>
                                    <div className="handover-list-toolbar">
                                        <div className="handover-list-filters">
                                            <Input
                                                allowClear
                                                placeholder="Tìm mã đơn, tên/mã NB, khoa hoặc barcode..."
                                                prefix={<SearchOutlined style={{ color: 'var(--c-text-subtle)' }} />}
                                                value={reservedSearch}
                                                onChange={(e) => setReservedSearch(e.target.value)}
                                                style={{ width: 290 }}
                                            />
                                            <Select
                                                showSearch
                                                optionFilterProp="label"
                                                value={selectedRequestFilterId}
                                                options={requestFilterOptions}
                                                style={{ width: 280 }}
                                                onChange={(val) => setSelectedRequestFilterId(val)}
                                            />
                                            <Select
                                                value={reservedUrgency}
                                                options={URGENCY_FILTER_OPTIONS}
                                                style={{ width: 190 }}
                                                onChange={(val) => setReservedUrgency(val)}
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
                                            loading={reservedRequestsQuery.isLoading || reservedRequestsQuery.isFetching}
                                            onRow={(record) => ({
                                                onClick: () => toggleRequestRow(record.requestId),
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
                                                                toggleRequestRow(record.requestId)
                                                            }}
                                                        />
                                                    )
                                                },
                                                expandedRowRender: (record) => (
                                                    <div
                                                        className={`handover-expand-collapse ${
                                                            openExpandedKeys.includes(record.requestId) ? 'is-open' : ''
                                                        }`}
                                                    >
                                                        <div className="handover-expand-collapse__inner">
                                                            <div className="handover-expand-collapse__content">
                                                                <Table<ReservedHandoverBagDto>
                                                                    size="small"
                                                                    columns={buildBagColumnsForRequest()}
                                                                    dataSource={record.bags}
                                                                    rowKey="bagId"
                                                                    pagination={false}
                                                                />
                                                            </div>
                                                        </div>
                                                    </div>
                                                ),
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
                                <div style={{ display: 'grid', gap: 14 }}>
                                    <Alert
                                        type="info"
                                        showIcon
                                        message="Theo dõi trạng thái Lô bàn giao"
                                        description="Lô ở trạng thái PREPARING cần quét đủ từng túi và bấm 'Chốt xuất kho & Tạo mã lô'. Lô DISPATCHED đã khóa danh sách và sẵn sàng để Lâm sàng quét mã lô 1 lần nhận hàng."
                                    />

                                    {pendingSessionsQuery.isLoading ? (
                                        <div style={{ padding: 36, textAlign: 'center' }}>
                                            <Spin tip="Đang tải danh sách lô bàn giao..." />
                                        </div>
                                    ) : pendingSessions.length === 0 ? (
                                        <Empty
                                            image={Empty.PRESENTED_IMAGE_SIMPLE}
                                            description="Hiện không có lô bàn giao nào đang đóng gói hoặc chờ Lâm sàng nhận."
                                        />
                                    ) : (
                                        <div className="handover-session-list">
                                            {pendingSessions.map((session) => {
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
                                                                    <StatusPill tone="info" dot={false}>{session.requestCode}</StatusPill>
                                                                    <UrgencyTag level={session.urgencyLevel} />
                                                                    <StatusPill tone={isPreparing ? 'primary' : 'info'}>
                                                                        {isPreparing
                                                                            ? `Đang quét (${session.scannedItemsCount}/${session.totalItemsCount})`
                                                                            : 'Đã chốt xuất kho'}
                                                                    </StatusPill>
                                                                </div>
                                                                <div className="handover-session-card__meta">
                                                                    NB: <strong>{session.patientName}</strong> ({session.patientCode}) -{' '}
                                                                    {session.departmentName || 'Khoa điều trị'} - BS {session.doctorName || '—'}
                                                                </div>
                                                            </div>
                                                            <div className="handover-session-card__badges">
                                                                <BloodGroupTag value={session.patientBloodType} size="sm" />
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
                                                                        onClick={() => {
                                                                            setActivePreparingId(session.handoverSessionId)
                                                                            window.scrollTo({ top: 0, behavior: 'smooth' })
                                                                        }}
                                                                    >
                                                                        Tiếp tục quét túi
                                                                    </Button>
                                                                ) : (
                                                                    <Button
                                                                        type="primary"
                                                                        size="small"
                                                                        icon={<PrinterOutlined />}
                                                                        onClick={() => setSlipModalBatch(session)}
                                                                    >
                                                                        In phiếu mã lô
                                                                    </Button>
                                                                )}
                                                                <Button
                                                                    size="small"
                                                                    icon={<EyeOutlined />}
                                                                    onClick={() =>
                                                                        navigate(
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
                                                                    onClick={() => {
                                                                        setCancelTargetSession(session)
                                                                        setCancelReason('')
                                                                    }}
                                                                >
                                                                    Hủy lô
                                                                </Button>
                                                            </div>
                                                        </div>
                                                    </div>
                                                )
                                            })}
                                        </div>
                                    )}
                                </div>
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
                                <div style={{ display: 'grid', gap: 14 }}>
                                    <div className="handover-list-toolbar">
                                        <div className="handover-list-filters">
                                            <Input
                                                allowClear
                                                placeholder="Tìm theo mã barcode túi máu..."
                                                prefix={<SearchOutlined style={{ color: 'var(--c-text-subtle)' }} />}
                                                value={handedSearch}
                                                onChange={(e) => {
                                                    setHandedSearch(e.target.value)
                                                    setHandedPage(1)
                                                }}
                                                style={{ width: 240 }}
                                            />
                                            <Select
                                                value={handedStatus}
                                                options={HANDED_OVER_STATUS_OPTIONS}
                                                style={{ width: 270 }}
                                                onChange={(val) => {
                                                    setHandedStatus(val)
                                                    setHandedPage(1)
                                                }}
                                            />
                                            <Select
                                                value={handedBloodGroup}
                                                options={BLOOD_GROUP_OPTIONS}
                                                style={{ width: 165 }}
                                                onChange={(val) => {
                                                    setHandedBloodGroup(val)
                                                    setHandedPage(1)
                                                }}
                                            />
                                            <Select
                                                value={handedComponent}
                                                options={COMPONENT_OPTIONS}
                                                style={{ width: 200 }}
                                                onChange={(val) => {
                                                    setHandedComponent(val)
                                                    setHandedPage(1)
                                                }}
                                            />
                                        </div>
                                    </div>

                                    {!canScanBag ? (
                                        <Alert
                                            type="warning"
                                            showIcon
                                            message="Tài khoản chưa có quyền tra cứu danh sách túi máu đã bàn giao."
                                        />
                                    ) : (
                                        <Table
                                            columns={handedColumns}
                                            dataSource={handedQuery.data?.items ?? []}
                                            rowKey="bagId"
                                            loading={handedQuery.isLoading || handedQuery.isFetching}
                                            locale={{
                                                emptyText: (
                                                    <Empty
                                                        image={Empty.PRESENTED_IMAGE_SIMPLE}
                                                        description="Chưa có túi máu nào phù hợp với bộ lọc đã bàn giao."
                                                    />
                                                ),
                                            }}
                                            pagination={{
                                                current: handedPage,
                                                pageSize: 10,
                                                total: handedTotal,
                                                onChange: (p) => setHandedPage(p),
                                                showTotal: (total, range) => `${range[0]}–${range[1]} / ${total} túi đã bàn giao`,
                                            }}
                                        />
                                    )}
                                </div>
                            ),
                        },
                    ]}
                />
            </section>

            <Modal
                title={
                    cancelTargetSession
                        ? `Hủy lô bàn giao ${cancelTargetSession.batchCode || cancelTargetSession.sessionCode}`
                        : 'Hủy lô bàn giao'
                }
                open={Boolean(cancelTargetSession)}
                onCancel={() => {
                    if (!cancelSessionMutation.isPending) {
                        setCancelTargetSession(null)
                        setCancelReason('')
                    }
                }}
                onOk={() => void handleConfirmCancelSession()}
                okText="Xác nhận hủy"
                cancelText="Đóng"
                okButtonProps={{ danger: true, loading: cancelSessionMutation.isPending }}
            >
                <div style={{ display: 'grid', gap: 12 }}>
                    <Alert
                        type="info"
                        showIcon
                        message="Túi máu giữ nguyên trạng thái giữ chỗ"
                        description="Khi hủy lô, toàn bộ túi máu vẫn giữ nguyên giữ chỗ cho phiếu yêu cầu để mở lại lô mới sau."
                    />
                    <Input.TextArea
                        rows={3}
                        maxLength={255}
                        showCount
                        placeholder="Nhập lý do hủy lô (không bắt buộc)..."
                        value={cancelReason}
                        onChange={(e) => setCancelReason(e.target.value)}
                    />
                </div>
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

            <Drawer
                title={detailBag ? `Chi tiết bàn giao túi máu ${detailBag.barcode}` : 'Chi tiết bàn giao'}
                open={Boolean(detailBag)}
                width={620}
                onClose={() => {
                    setDetailBag(null)
                    setDetailScan(null)
                    setDetailError(null)
                }}
            >
                {detailBag && (
                    <div style={{ display: 'grid', gap: 18 }}>
                        <div className="handover-bag-banner">
                            <div className="handover-bag-banner__left">
                                <BloodGroupTag value={detailBag.bloodGroup} size="lg" />
                                <div>
                                    <div className="handover-bag-banner__label">Mã túi máu</div>
                                    <div className="handover-bag-banner__code">{detailBag.barcode}</div>
                                    <div className="handover-bag-banner__meta">
                                        {detailBag.componentTypeName} ({detailBag.componentTypeCode}) - {detailBag.volumeMl} ml
                                    </div>
                                </div>
                            </div>
                            <BagStatusTag status={detailScan?.currentStatus || detailBag.status} label={detailScan?.currentStatusLabel} />
                        </div>

                        <div style={{ width: 200 }}>
                            <BarcodeSvg value={detailBag.barcode} height={44} />
                        </div>

                        <div className="handover-detail-box" style={{ padding: 16 }}>
                            <div className="handover-detail-box__eyebrow">Thông tin túi máu &amp; bàn giao</div>
                            <div className="handover-kv">
                                <span>Ngày lấy máu</span>
                                <strong>{formatDateTime(detailScan?.collectedAt || detailBag.collectedAt)}</strong>
                            </div>
                            <div className="handover-kv">
                                <span>Hạn sử dụng</span>
                                <strong>{formatDateTime(detailScan?.expiredAt || detailBag.expiredAt)}</strong>
                            </div>
                            <div className="handover-kv">
                                <span>Phiếu yêu cầu liên quan</span>
                                <strong>
                                    {detailReqCode ? <StatusPill tone="info" dot={false}>{detailReqCode}</StatusPill> : '—'}
                                </strong>
                            </div>
                            <div className="handover-kv">
                                <span>Người xuất kho bàn giao</span>
                                <strong>{detailIssuedLog?.performedBy || '—'}</strong>
                            </div>
                            <div className="handover-kv">
                                <span>Thời gian xuất kho</span>
                                <strong>{detailIssuedLog?.timestamp ? formatDateTime(detailIssuedLog.timestamp) : '—'}</strong>
                            </div>
                            {detailReservedLog && (
                                <div className="handover-kv" style={{ borderBottom: 'none' }}>
                                    <span>Giữ chỗ trước đó</span>
                                    <strong>
                                        {detailReservedLog.performedBy} - {formatDateTime(detailReservedLog.timestamp)}
                                    </strong>
                                </div>
                            )}
                        </div>

                        <div className="handover-detail-box" style={{ padding: 16 }}>
                            <div className="handover-detail-box__eyebrow">Vòng đời túi máu</div>
                            {detailLoading ? (
                                <div style={{ padding: 24, textAlign: 'center' }}>
                                    <Spin tip="Đang tải vòng đời túi máu..." />
                                </div>
                            ) : detailError ? (
                                <Alert type="error" showIcon message={detailError} />
                            ) : detailScan ? (
                                <ul className="handover-timeline-list">
                                    {detailScan.timeline.map((step) => (
                                        <li
                                            key={step.step}
                                            className={`handover-timeline-item ${step.completed ? 'is-done' : ''}`}
                                        >
                                            <div className="handover-timeline-item__left">
                                                <span className="handover-timeline-step">
                                                    {step.completed ? '✓' : step.step}
                                                </span>
                                                <span>{step.name}</span>
                                            </div>
                                            <span
                                                style={{
                                                    fontSize: 'var(--text-xs)',
                                                    color: step.completed ? 'var(--c-success)' : 'var(--c-text-subtle)',
                                                }}
                                            >
                                                {step.completed ? 'Đã hoàn thành' : 'Chưa thực hiện'}
                                            </span>
                                        </li>
                                    ))}
                                </ul>
                            ) : null}
                        </div>
                    </div>
                )}
            </Drawer>
        </PageContainer>
    )
}
