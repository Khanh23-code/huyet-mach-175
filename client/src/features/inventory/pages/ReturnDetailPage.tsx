import { useCallback, useEffect, useMemo, useState } from 'react'
import { Alert, App, Button, Checkbox, Input, Popconfirm, Result, Segmented, Select, Spin, Table, Tag } from 'antd'
import type { ColumnsType } from 'antd/es/table'
import {
    ArrowLeftOutlined,
    CheckCircleOutlined,
    CheckOutlined,
    CloseOutlined,
    DeleteOutlined,
    WarningOutlined,
} from '@ant-design/icons'
import { useLocation, useNavigate, useParams } from 'react-router-dom'
import { usePermission } from '@/features/auth/usePermission'
import { PERMISSIONS } from '@/config/permissions'
import { parseApiError } from '@/services/apiError'
import { formatDateTime } from '@/shared/formatters/date'
import { playScanBeep } from '@/shared/utils/scanSound'
import {
    BarcodeSvg,
    BloodGroupTag,
    PageContainer,
    PageHeader,
    SectionCard,
    StatusPill,
} from '@/shared/components'
import { BagStatusTag } from '../components/StockBadges'
import { useStorageLocations } from '../hooks'
import { storageZoneMeta } from '../stockFormat'
import { returnsApi } from '../returnsApi'
import { useProcessBloodReturn, useReceiveReturnBatch } from '../returnsHooks'
import type {
    BloodReturnInspectionChecklistDto,
    ProcessBloodReturnResponse,
    ReturnBatchDto,
    ReturnBatchItemDto,
    ReturnInspectionDto,
} from '../returnsTypes'
import '@/shared/styles/HandoverLayout.css'
import './ReturnPages.css'

interface LocationState {
    inspection?: ReturnInspectionDto
    batch?: ReturnBatchDto
}

const DEFAULT_CHECKLIST: BloodReturnInspectionChecklistDto = {
    isBagIntact: false,
    isLabelClear: false,
    isTempInRange: false,
    isOutsideTimeValid: false,
    isUnusedFullVolume: false,
}

function getChecklistItems(
    inspection: ReturnInspectionDto,
): { key: keyof BloodReturnInspectionChecklistDto; label: string }[] {
    const tempRangeText =
        inspection.storageTemperatureLabel || `${inspection.minTemp}°C đến ${inspection.maxTemp}°C`
    const outsideLimitText =
        inspection.maxOutsideMinutesForRestock != null
            ? `Thời gian ngoài thiết bị bảo quản ≤ ${inspection.maxOutsideMinutesForRestock} phút`
            : 'Thời gian ngoài thiết bị bảo quản hợp lệ (không giới hạn phút theo cấu hình)'
    const elapsedText =
        inspection.minutesSinceIssued != null
            ? ` (đã xuất kho khoảng ${Math.round(inspection.minutesSinceIssued)} phút)`
            : ''

    return [
        { key: 'isBagIntact', label: 'Túi máu vẫn còn nguyên vẹn, không rò rỉ' },
        { key: 'isLabelClear', label: 'Nhãn nhận diện còn rõ ràng, không bị xóa' },
        { key: 'isTempInRange', label: `Nhiệt độ bảo quản trong giới hạn (${tempRangeText})` },
        { key: 'isOutsideTimeValid', label: `${outsideLimitText}${elapsedText}` },
        { key: 'isUnusedFullVolume', label: 'Chưa được sử dụng một phần (toàn bộ thể tích)' },
    ]
}

export default function ReturnDetailPage() {
    const { message } = App.useApp()
    const navigate = useNavigate()
    const { barcode: rawParam } = useParams<{ barcode: string }>()
    const location = useLocation()
    const state = (location.state as LocationState | null) ?? null

    const { can } = usePermission()
    const canApprove = can(PERMISSIONS.BLOOD_RETURN_APPROVE)
    const processMutation = useProcessBloodReturn()
    const receiveBatchMutation = useReceiveReturnBatch()

    const decodedParam = rawParam ? decodeURIComponent(rawParam).trim() : ''
    const isBatchMode = Boolean(state?.batch || /^LOT-RT-/i.test(decodedParam))

    const [batch, setBatch] = useState<ReturnBatchDto | null>(() =>
        state?.batch && (!decodedParam || state.batch.batchCode.toLowerCase() === decodedParam.toLowerCase())
            ? state.batch
            : null,
    )
    const [selectedBagBarcode, setSelectedBagBarcode] = useState<string | null>(null)
    const [fetchedInspection, setFetchedInspection] = useState<ReturnInspectionDto | null>(() =>
        !isBatchMode && state?.inspection && state.inspection.barcode.toLowerCase() === decodedParam.toLowerCase()
            ? state.inspection
            : null,
    )
    const [loading, setLoading] = useState<boolean>(() => {
        if (!decodedParam) return false
        if (isBatchMode) return !state?.batch
        return !(state?.inspection && state.inspection.barcode.toLowerCase() === decodedParam.toLowerCase())
    })
    const [loadingBagInspection, setLoadingBagInspection] = useState(false)
    const [loadError, setLoadError] = useState<string | null>(() =>
        decodedParam ? null : 'Không có mã lô hoặc barcode túi máu hoàn trả để tra cứu.',
    )

    const [nowMs] = useState(() => Date.now())
    const [decisionMode, setDecisionMode] = useState<'RESTOCK' | 'DISCARD'>('RESTOCK')
    const [checklist, setChecklist] = useState<BloodReturnInspectionChecklistDto>(DEFAULT_CHECKLIST)
    const [selectedRestockLocationId, setSelectedRestockLocationId] = useState<string | undefined>(undefined)
    const [selectedDiscardLocationId, setSelectedDiscardLocationId] = useState<string | undefined>(undefined)
    const [discardReason, setDiscardReason] = useState<string>('')
    const [submitError, setSubmitError] = useState<string | null>(null)
    const [result, setResult] = useState<ProcessBloodReturnResponse | null>(null)

    const inspection = fetchedInspection

    const { data: locationsPage, isLoading: isLocationsLoading } = useStorageLocations()

    const activeLocations = useMemo(
        () => (locationsPage?.items || []).filter((loc) => loc.isActive && !loc.isFull),
        [locationsPage],
    )

    // RESTOCK: chỉ lọc các ngăn thuộc phân vùng RELEASED khớp dải nhiệt độ chế phẩm
    const suitableReleasedLocations = useMemo(() => {
        const released = activeLocations.filter((loc) => loc.zone === 'RELEASED')
        if (!inspection) return released
        return released.filter(
            (loc) =>
                loc.targetTemperature >= inspection.minTemp &&
                loc.targetTemperature <= inspection.maxTemp,
        )
    }, [activeLocations, inspection])

    // DISCARD: chỉ lọc các ngăn thuộc phân vùng DISPOSAL_HOLD (từ chối tái nhập / cách ly chờ hủy)
    const disposalHoldLocations = useMemo(
        () => activeLocations.filter((loc) => loc.zone === 'DISPOSAL_HOLD'),
        [activeLocations],
    )

    const defaultRestockLocationId = useMemo(() => {
        if (!inspection) return undefined
        if (
            inspection.previousLocationId &&
            suitableReleasedLocations.some((l) => l.locationId === inspection.previousLocationId)
        ) {
            return inspection.previousLocationId
        }
        return suitableReleasedLocations[0]?.locationId
    }, [inspection, suitableReleasedLocations])

    const effectiveRestockLocationId = selectedRestockLocationId ?? defaultRestockLocationId

    const loadBagForInspection = useCallback(async (bagBarcode: string) => {
        setLoadingBagInspection(true)
        setSubmitError(null)
        setResult(null)
        setChecklist(DEFAULT_CHECKLIST)
        setSelectedRestockLocationId(undefined)
        setSelectedDiscardLocationId(undefined)
        setDiscardReason('')

        try {
            const res = await returnsApi.scan(bagBarcode)
            setFetchedInspection(res)
            const blocked =
                res.isExpired ||
                new Date(res.expiredAt).getTime() <= Date.now() ||
                !res.allowRestock ||
                res.previousRestockCount >= res.maxRestockCount ||
                res.requiresMandatoryDiscard
            setDecisionMode(blocked ? 'DISCARD' : 'RESTOCK')
        } catch (err) {
            message.error(parseApiError(err).message)
            setFetchedInspection(null)
        } finally {
            setLoadingBagInspection(false)
        }
    }, [message])

    const refreshBatch = useCallback(
        async (batchCode: string, preferredBarcode?: string | null) => {
            const latest = await returnsApi.getBatchByCode(batchCode)
            setBatch(latest)

            const pendingItem =
                (preferredBarcode
                    ? latest.items.find(
                          (i) =>
                              i.barcode.toLowerCase() === preferredBarcode.toLowerCase() &&
                              i.finalAction === 'PENDING_INSPECTION',
                      )
                    : undefined) ?? latest.items.find((i) => i.finalAction === 'PENDING_INSPECTION')

            if (pendingItem && latest.status === 'RECEIVED_AT_BBNK') {
                setSelectedBagBarcode(pendingItem.barcode)
                await loadBagForInspection(pendingItem.barcode)
            } else {
                setSelectedBagBarcode(null)
                setFetchedInspection(null)
            }
            return latest
        },
        [loadBagForInspection],
    )

    useEffect(() => {
        if (!decodedParam) return

        let cancelled = false
        if (isBatchMode) {
            const initBatch = async () => {
                setLoading(true)
                setLoadError(null)
                try {
                    const b = state?.batch ?? (await returnsApi.getBatchByCode(decodedParam))
                    if (cancelled) return
                    setBatch(b)
                    const firstPending = b.items.find((i) => i.finalAction === 'PENDING_INSPECTION')
                    if (firstPending && b.status === 'RECEIVED_AT_BBNK') {
                        setSelectedBagBarcode(firstPending.barcode)
                        await loadBagForInspection(firstPending.barcode)
                    }
                } catch (err) {
                    if (!cancelled) setLoadError(parseApiError(err).message)
                } finally {
                    if (!cancelled) setLoading(false)
                }
            }
            void initBatch()
        } else if (!state?.inspection) {
            setLoading(true)
            setLoadError(null)
            returnsApi
                .scan(decodedParam)
                .then((res) => {
                    if (cancelled) return
                    setFetchedInspection(res)
                    const blocked =
                        res.isExpired ||
                        new Date(res.expiredAt).getTime() <= Date.now() ||
                        !res.allowRestock ||
                        res.previousRestockCount >= res.maxRestockCount ||
                        res.requiresMandatoryDiscard
                    setDecisionMode(blocked ? 'DISCARD' : 'RESTOCK')
                })
                .catch((err) => {
                    if (!cancelled) setLoadError(parseApiError(err).message)
                })
                .finally(() => {
                    if (!cancelled) setLoading(false)
                })
        } else {
            const res = state.inspection
            const blocked =
                res.isExpired ||
                new Date(res.expiredAt).getTime() <= Date.now() ||
                !res.allowRestock ||
                res.previousRestockCount >= res.maxRestockCount ||
                res.requiresMandatoryDiscard
            setDecisionMode(blocked ? 'DISCARD' : 'RESTOCK')
        }

        return () => {
            cancelled = true
        }
    }, [decodedParam, isBatchMode, loadBagForInspection, state])

    const checklistItems = useMemo(
        () => (inspection ? getChecklistItems(inspection) : []),
        [inspection],
    )

    const allChecked =
        checklistItems.length > 0 && checklistItems.every((item) => checklist[item.key])

    const isExpired = Boolean(
        inspection && (inspection.isExpired || new Date(inspection.expiredAt).getTime() <= nowMs),
    )

    const restockBlockedByPolicy = Boolean(
        inspection &&
            (isExpired ||
                !inspection.allowRestock ||
                inspection.previousRestockCount >= inspection.maxRestockCount ||
                inspection.requiresMandatoryDiscard),
    )

    const batchLockedPendingReceipt = Boolean(batch && batch.status === 'DISPATCHED')

    const canRestock = Boolean(
        inspection &&
            !batchLockedPendingReceipt &&
            !result &&
            canApprove &&
            decisionMode === 'RESTOCK' &&
            !restockBlockedByPolicy &&
            allChecked &&
            effectiveRestockLocationId &&
            !processMutation.isPending,
    )

    const canDiscard = Boolean(
        inspection &&
            !batchLockedPendingReceipt &&
            !result &&
            canApprove &&
            decisionMode === 'DISCARD' &&
            selectedDiscardLocationId &&
            !processMutation.isPending,
    )

    const handleReceiveBatchHere = async () => {
        if (!batch || !canApprove || receiveBatchMutation.isPending) return
        try {
            const received = await receiveBatchMutation.mutateAsync({
                batchCode: batch.batchCode,
            })
            playScanBeep('success')
            setBatch(received)
            message.success(`Đã xác nhận nhận lô ${received.batchCode}!`)
            const firstPending = received.items.find((i) => i.finalAction === 'PENDING_INSPECTION')
            if (firstPending) {
                setSelectedBagBarcode(firstPending.barcode)
                await loadBagForInspection(firstPending.barcode)
            }
        } catch (err) {
            playScanBeep('error')
            message.error(parseApiError(err).message)
        }
    }

    const handleProcess = async (action: 'RESTOCK' | 'DISCARD') => {
        if (!inspection || result || processMutation.isPending) return
        if (action === 'RESTOCK' && !canRestock) return
        if (action === 'DISCARD' && !canDiscard) return

        setSubmitError(null)
        try {
            const res = await processMutation.mutateAsync({
                returnId: inspection.returnId,
                body: {
                    action,
                    checklist,
                    newStorageLocationId:
                        action === 'RESTOCK'
                            ? effectiveRestockLocationId
                            : selectedDiscardLocationId,
                    discardReason:
                        action === 'DISCARD' && discardReason.trim()
                            ? discardReason.trim()
                            : undefined,
                },
            })
            playScanBeep('success')
            message.success(res.message)

            if (batch) {
                const updatedBatch = await returnsApi.getBatchByCode(batch.batchCode)
                setBatch(updatedBatch)
                const nextPending = updatedBatch.items.find((i) => i.finalAction === 'PENDING_INSPECTION')
                if (nextPending) {
                    setSelectedBagBarcode(nextPending.barcode)
                    await loadBagForInspection(nextPending.barcode)
                } else {
                    setResult(res)
                }
            } else {
                setResult(res)
            }
        } catch (err) {
            playScanBeep('error')
            const msg = parseApiError(err).message
            setSubmitError(msg)
            message.error(msg)
        }
    }

    const batchItemColumns: ColumnsType<ReturnBatchItemDto> = useMemo(
        () => [
            {
                title: 'MÃ TÚI',
                dataIndex: 'barcode',
                key: 'barcode',
                render: (v: string) => <span className="handover-code-mono">{v}</span>,
            },
            {
                title: 'NHÓM / CHẾ PHẨM',
                key: 'comp',
                render: (_, r) => (
                    <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
                        <BloodGroupTag value={r.bloodType} size="sm" />
                        <span>
                            {r.componentName} ({r.volumeMl} ml)
                        </span>
                    </div>
                ),
            },
            {
                title: 'LÝ DO TRẢ',
                dataIndex: 'returnReason',
                key: 'reason',
                render: (v: string, r) => (
                    <div>
                        <div>{v}</div>
                        {r.requiresMandatoryDiscard && (
                            <Tag color="error" style={{ marginTop: 2 }}>
                                Bắt buộc hủy
                            </Tag>
                        )}
                    </div>
                ),
            },
            {
                title: 'TRẠNG THÁI KIỂM ĐỊNH',
                dataIndex: 'finalAction',
                key: 'finalAction',
                width: 190,
                render: (act: ReturnBatchItemDto['finalAction']) => {
                    if (act === 'RESTOCK') return <StatusPill tone="success">Đã tái nhập kho (RESTOCK)</StatusPill>
                    if (act === 'DISCARD') return <StatusPill tone="danger">Chuyển hủy (DISCARD)</StatusPill>
                    if (act === 'CANCELLED') return <StatusPill tone="neutral">Đã hủy phiếu</StatusPill>
                    return <StatusPill tone="warning">Chờ kiểm định</StatusPill>
                },
            },
            {
                title: 'CHỌN KIỂM ĐỊNH',
                key: 'select',
                align: 'right',
                width: 140,
                render: (_, r) => {
                    if (r.finalAction !== 'PENDING_INSPECTION') return '—'
                    const isSelected = selectedBagBarcode?.toLowerCase() === r.barcode.toLowerCase()
                    return (
                        <Button
                            size="small"
                            type={isSelected ? 'primary' : 'default'}
                            disabled={batchLockedPendingReceipt || loadingBagInspection}
                            onClick={() => {
                                setSelectedBagBarcode(r.barcode)
                                void loadBagForInspection(r.barcode)
                            }}
                        >
                            {isSelected ? 'Đang kiểm định' : 'Kiểm định túi'}
                        </Button>
                    )
                },
            },
        ],
        [batchLockedPendingReceipt, loadBagForInspection, loadingBagInspection, selectedBagBarcode],
    )

    return (
        <PageContainer>
            <PageHeader
                breadcrumb={[
                    { title: 'Túi máu & Kho' },
                    { title: 'Tiếp nhận hoàn trả', path: '/inventory/returns' },
                    { title: batch?.batchCode || inspection?.barcode || 'Kiểm định hoàn trả' },
                ]}
                backTo="/inventory/returns"
                title={batch ? `Kiểm định Lô hoàn trả ${batch.batchCode}` : 'Kiểm định túi máu hoàn trả'}
                subtitle="Bước 3 — BBNK kiểm định từng túi trong lô sau khi đã nhận thùng: chọn RESTOCK (Kho sạch RELEASED) hoặc DISCARD (Khu chờ hủy)."
                extra={
                    batch ? (
                        <StatusPill
                            tone={
                                batch.status === 'COMPLETED'
                                    ? 'success'
                                    : batch.status === 'RECEIVED_AT_BBNK'
                                      ? 'info'
                                      : 'warning'
                            }
                        >
                            {batch.status === 'COMPLETED'
                                ? 'Đã kiểm định đủ lô'
                                : batch.status === 'RECEIVED_AT_BBNK'
                                  ? `Còn ${batch.pendingInspectionCount}/${batch.totalItems} túi chờ kiểm định`
                                  : 'Chờ xác nhận nhận lô'}
                        </StatusPill>
                    ) : (
                        <StatusPill tone={result ? 'success' : 'warning'}>
                            {result ? 'Đã kiểm định' : 'Chờ kiểm định BBNK'}
                        </StatusPill>
                    )
                }
            />

            {loading ? (
                <SectionCard bodyClassName="return-loading-body">
                    <Spin tip="Đang tải thông tin lô / túi máu hoàn trả..." />
                </SectionCard>
            ) : loadError || (!batch && !inspection) ? (
                <SectionCard>
                    <Result
                        status="warning"
                        title="Không thể tra cứu thông tin hoàn trả"
                        subTitle={loadError || 'Vui lòng quay lại màn hình quét mã lô để kiểm tra lại.'}
                        extra={
                            <Button type="primary" icon={<ArrowLeftOutlined />} onClick={() => navigate('/inventory/returns')}>
                                Quay lại màn hình quét
                            </Button>
                        }
                    />
                </SectionCard>
            ) : (
                <div style={{ display: 'grid', gap: 20 }}>
                    {batch && (
                        <SectionCard
                            title={`Lô hoàn trả ${batch.batchCode} (${batch.departmentName})`}
                            subtitle={`Xuất trả lúc ${formatDateTime(batch.dispatchedAt || batch.createdAt)}${
                                batch.receivedAt ? ` · BBNK nhận lúc ${formatDateTime(batch.receivedAt)} (${batch.receivedByName || 'KTV'})` : ''
                            }`}
                            extra={
                                <div style={{ width: 170 }}>
                                    <BarcodeSvg value={batch.batchCode} height={42} />
                                </div>
                            }
                        >
                            <div style={{ display: 'grid', gap: 14 }}>
                                {batch.status === 'DISPATCHED' && (
                                    <Alert
                                        type="warning"
                                        showIcon
                                        message="Lô hoàn trả chưa được chốt nhận bàn giao tại BBNK"
                                        description="Vui lòng bấm 'Xác nhận nhận lô hoàn trả' trước khi bắt đầu kiểm định từng túi bên trong."
                                        action={
                                            <Button
                                                type="primary"
                                                icon={<CheckCircleOutlined />}
                                                loading={receiveBatchMutation.isPending}
                                                disabled={!canApprove}
                                                onClick={() => void handleReceiveBatchHere()}
                                            >
                                                Xác nhận nhận lô
                                            </Button>
                                        }
                                    />
                                )}

                                {batch.status === 'COMPLETED' && (
                                    <Alert
                                        type="success"
                                        showIcon
                                        icon={<CheckCircleOutlined />}
                                        message={`Đã hoàn tất kiểm định toàn bộ ${batch.totalItems} túi trong lô ${batch.batchCode}`}
                                        description={`Tái nhập kho: ${batch.restockedCount} túi · Chuyển khu chờ hủy: ${batch.discardedCount} túi.`}
                                    />
                                )}

                                <Table<ReturnBatchItemDto>
                                    size="small"
                                    rowKey="returnId"
                                    pagination={false}
                                    columns={batchItemColumns}
                                    dataSource={batch.items}
                                    rowClassName={(r) =>
                                        selectedBagBarcode?.toLowerCase() === r.barcode.toLowerCase()
                                            ? 'handover-row-matched'
                                            : ''
                                    }
                                />
                            </div>
                        </SectionCard>
                    )}

                    {loadingBagInspection ? (
                        <SectionCard bodyClassName="return-loading-body">
                            <Spin tip="Đang tải thông tin kiểm định túi máu..." />
                        </SectionCard>
                    ) : (
                        inspection && (
                            <div className="return-detail-grid">
                                <SectionCard
                                    title={`Kiểm định túi ${inspection.barcode}`}
                                    subtitle="Dữ liệu túi máu, cấu hình tái nhập chế phẩm và bảng kiểm 5 điều kiện bảo quản."
                                    bodyClassName="return-stack"
                                >
                                    <div className={`return-bag-pill ${restockBlockedByPolicy ? 'is-expired' : ''}`}>
                                        <div className="return-bag-pill__left">
                                            <BloodGroupTag value={inspection.bloodType} size="lg" />
                                            <div>
                                                <div className="handover-bag-banner__code">{inspection.barcode}</div>
                                                <div className="handover-bag-banner__meta">
                                                    {inspection.componentName} ({inspection.componentCode}) - {inspection.volumeMl} ml - Hạn{' '}
                                                    {formatDateTime(inspection.expiredAt)}
                                                </div>
                                            </div>
                                        </div>
                                        <BagStatusTag status={inspection.bagStatus} />
                                    </div>

                                    {restockBlockedByPolicy && (
                                        <Alert
                                            type="error"
                                            showIcon
                                            icon={<WarningOutlined />}
                                            message="Không đủ điều kiện tái nhập kho — Bắt buộc chọn DISCARD (Chuyển hủy)"
                                            description={
                                                <div style={{ display: 'grid', gap: 4, marginTop: 4 }}>
                                                    {inspection.mandatoryDiscardReasons?.length > 0 ? (
                                                        inspection.mandatoryDiscardReasons.map((reason, idx) => (
                                                            <div key={`${reason}-${idx}`}>- {reason}</div>
                                                        ))
                                                    ) : (
                                                        <div>
                                                            Túi máu đã hết hạn, chế phẩm không cho phép tái nhập hoặc vượt giới hạn tái nhập.
                                                        </div>
                                                    )}
                                                </div>
                                            }
                                        />
                                    )}

                                    {inspection.clinicalChecklistWarnings?.length > 0 && (
                                        <Alert
                                            type="warning"
                                            showIcon
                                            message="Cảnh báo bảng kiểm từ Khoa Lâm sàng"
                                            description={
                                                <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6, marginTop: 6 }}>
                                                    {inspection.clinicalChecklistWarnings.map((w, idx) => (
                                                        <Tag key={`${w}-${idx}`} color="warning" style={{ margin: 0 }}>
                                                            {w}
                                                        </Tag>
                                                    ))}
                                                </div>
                                            }
                                        />
                                    )}

                                    <div className="handover-detail-grid">
                                        <div className="handover-kv">
                                            <span>Mã phiếu hoàn trả</span>
                                            <strong>{inspection.returnCode}</strong>
                                        </div>
                                        <div className="handover-kv">
                                            <span>Khoa / Người bệnh</span>
                                            <strong>
                                                {inspection.departmentName || '—'} · {inspection.patientName} ({inspection.patientCode})
                                            </strong>
                                        </div>
                                        <div className="handover-kv">
                                            <span>Dải nhiệt độ yêu cầu</span>
                                            <strong>
                                                {inspection.storageTemperatureLabel} ({inspection.minTemp}°C – {inspection.maxTemp}°C)
                                            </strong>
                                        </div>
                                        <div className="handover-kv">
                                            <span>Thời gian ngoài tủ</span>
                                            <strong>
                                                {inspection.minutesSinceIssued != null
                                                    ? `${Math.round(inspection.minutesSinceIssued)} phút`
                                                    : '—'}
                                            </strong>
                                        </div>
                                    </div>

                                    <div>
                                        <div className="return-field-label">Lý do hoàn trả từ Lâm sàng</div>
                                        <div className="return-reason-box">{inspection.returnReason}</div>
                                    </div>

                                    <div>
                                        <div className="return-field-label">
                                            Hướng xử lý túi máu <span className="return-field-req">*</span>
                                        </div>
                                        <Segmented<'RESTOCK' | 'DISCARD'>
                                            block
                                            value={decisionMode}
                                            onChange={(val) => {
                                                setDecisionMode(val)
                                                setSubmitError(null)
                                            }}
                                            options={[
                                                {
                                                    value: 'RESTOCK',
                                                    label: 'RESTOCK — Tái nhập kho sạch (RELEASED)',
                                                    disabled: restockBlockedByPolicy,
                                                },
                                                {
                                                    value: 'DISCARD',
                                                    label: 'DISCARD — Từ chối / Cách ly chờ hủy (DISPOSAL_HOLD)',
                                                },
                                            ]}
                                        />
                                    </div>

                                    {decisionMode === 'RESTOCK' && !result && (
                                        <>
                                            <div>
                                                <div className="return-field-label">
                                                    Bảng kiểm 5 điều kiện tái nhập kho <span className="return-field-req">*</span>
                                                </div>
                                                <div className="return-checklist">
                                                    {checklistItems.map((item) => {
                                                        const checked = checklist[item.key]
                                                        return (
                                                            <div
                                                                key={item.key}
                                                                className={`return-check-item ${checked ? 'is-checked' : ''}`}
                                                            >
                                                                <Checkbox
                                                                    style={{ width: '100%' }}
                                                                    checked={checked}
                                                                    disabled={restockBlockedByPolicy || processMutation.isPending}
                                                                    onChange={(e) => {
                                                                        setChecklist((prev) => ({ ...prev, [item.key]: e.target.checked }))
                                                                        if (submitError) setSubmitError(null)
                                                                    }}
                                                                >
                                                                    <span className="return-check-item__label">{item.label}</span>
                                                                </Checkbox>
                                                            </div>
                                                        )
                                                    })}
                                                </div>
                                            </div>

                                            <div>
                                                <label htmlFor="restock-location-select" className="return-field-label">
                                                    Chọn ngăn tủ phân vùng Kho sạch (RELEASED · {inspection.minTemp}°C đến {inspection.maxTemp}°C){' '}
                                                    <span className="return-field-req">*</span>
                                                </label>
                                                <Select
                                                    id="restock-location-select"
                                                    size="large"
                                                    style={{ width: '100%' }}
                                                    loading={isLocationsLoading}
                                                    disabled={processMutation.isPending}
                                                    placeholder={`Chọn ngăn tủ Kho sạch (${inspection.minTemp}°C đến ${inspection.maxTemp}°C)...`}
                                                    value={effectiveRestockLocationId}
                                                    onChange={(val) => {
                                                        setSelectedRestockLocationId(val)
                                                        if (submitError) setSubmitError(null)
                                                    }}
                                                    options={suitableReleasedLocations.map((loc) => ({
                                                        value: loc.locationId,
                                                        label: `${loc.refrigeratorName} - ${loc.shelfNumber} (${loc.currentBagsCount} túi · ${loc.targetTemperature}°C · ${storageZoneMeta(loc.zone).shortLabel})`,
                                                    }))}
                                                />
                                                {!isLocationsLoading && suitableReleasedLocations.length === 0 && (
                                                    <Alert
                                                        type="warning"
                                                        showIcon
                                                        style={{ marginTop: 8 }}
                                                        message={`Không tìm thấy ngăn phân vùng RELEASED phù hợp dải nhiệt độ ${inspection.minTemp}°C đến ${inspection.maxTemp}°C.`}
                                                    />
                                                )}
                                            </div>
                                        </>
                                    )}

                                    {decisionMode === 'DISCARD' && !result && (
                                        <>
                                            <div>
                                                <label htmlFor="discard-location-select" className="return-field-label">
                                                    Chọn ngăn tủ phân vùng Cách ly chờ hủy (DISPOSAL_HOLD){' '}
                                                    <span className="return-field-req">*</span>
                                                </label>
                                                <Select
                                                    id="discard-location-select"
                                                    size="large"
                                                    allowClear
                                                    style={{ width: '100%' }}
                                                    loading={isLocationsLoading}
                                                    disabled={processMutation.isPending}
                                                    placeholder="Chọn ngăn tủ Cách ly chờ hủy (DISPOSAL_HOLD)..."
                                                    value={selectedDiscardLocationId}
                                                    onChange={(val) => {
                                                        setSelectedDiscardLocationId(val)
                                                        if (submitError) setSubmitError(null)
                                                    }}
                                                    options={disposalHoldLocations.map((loc) => ({
                                                        value: loc.locationId,
                                                        label: `${loc.refrigeratorName} - ${loc.shelfNumber} (${loc.currentBagsCount} túi · ${loc.targetTemperature}°C · ${storageZoneMeta(loc.zone).shortLabel})`,
                                                    }))}
                                                    notFoundContent="Chưa có ngăn tủ Cách ly chờ hủy còn chỗ"
                                                />
                                                {!isLocationsLoading && disposalHoldLocations.length === 0 && (
                                                    <Alert
                                                        type="error"
                                                        showIcon
                                                        style={{ marginTop: 8 }}
                                                        message="Chưa có ngăn thuộc phân vùng Cách ly chờ hủy (DISPOSAL_HOLD) đang hoạt động và còn chỗ."
                                                    />
                                                )}
                                            </div>

                                            <div>
                                                <label htmlFor="discard-reason-input" className="return-field-label">
                                                    Lý do từ chối / chuyển hủy
                                                </label>
                                                <Input
                                                    id="discard-reason-input"
                                                    maxLength={255}
                                                    placeholder="Ví dụ: Quá thời gian ngoài tủ cho phép, rách nhãn hoặc chế phẩm không tái nhập..."
                                                    value={discardReason}
                                                    disabled={processMutation.isPending}
                                                    onChange={(e) => setDiscardReason(e.target.value)}
                                                />
                                            </div>
                                        </>
                                    )}
                                </SectionCard>

                                <SectionCard
                                    title="Xác nhận quyết định kiểm định"
                                    subtitle="Lưu kết quả kiểm định cho túi đang chọn và chuyển ngay sang túi tiếp theo trong lô (nếu còn)."
                                    bodyClassName="return-stack"
                                >
                                    {submitError && (
                                        <Alert
                                            type="error"
                                            showIcon
                                            closable
                                            onClose={() => setSubmitError(null)}
                                            message="Xử lý hoàn trả thất bại"
                                            description={submitError}
                                        />
                                    )}

                                    {result ? (
                                        <div className="return-stack">
                                            <Alert
                                                type={result.finalAction === 'RESTOCK' ? 'success' : 'warning'}
                                                showIcon
                                                message={
                                                    result.finalAction === 'RESTOCK'
                                                        ? 'Đã tái nhập kho thành công'
                                                        : 'Đã chuyển khu chờ tiêu hủy'
                                                }
                                                description={result.message}
                                            />
                                            {result.finalAction === 'DISCARD' && (
                                                <Button
                                                    danger
                                                    type="primary"
                                                    icon={<DeleteOutlined />}
                                                    onClick={() =>
                                                        navigate(`/inventory/disposals?barcode=${encodeURIComponent(result.barcode)}&reason=DAMAGED_BAG`)
                                                    }
                                                >
                                                    Mở màn hình Lập biên bản tiêu hủy
                                                </Button>
                                            )}
                                            <Button icon={<ArrowLeftOutlined />} onClick={() => navigate('/inventory/returns')}>
                                                Quay lại danh sách lô hoàn trả
                                            </Button>
                                        </div>
                                    ) : (
                                        <>
                                            {decisionMode === 'RESTOCK' ? (
                                                <>
                                                    <Alert
                                                        type={canRestock ? 'success' : 'warning'}
                                                        showIcon
                                                        message={
                                                            canRestock
                                                                ? 'Đủ điều kiện tái nhập kho sạch (RELEASED)'
                                                                : 'Tích đủ 5 điều kiện bảo quản và chọn ngăn tủ RELEASED khớp nhiệt độ'
                                                        }
                                                    />
                                                    <Button
                                                        type="primary"
                                                        size="large"
                                                        icon={<CheckOutlined />}
                                                        loading={processMutation.isPending}
                                                        disabled={!canRestock}
                                                        onClick={() => void handleProcess('RESTOCK')}
                                                    >
                                                        Xác nhận Tái nhập kho (RESTOCK)
                                                    </Button>
                                                </>
                                            ) : (
                                                <>
                                                    <Alert
                                                        type={canDiscard ? 'warning' : 'error'}
                                                        showIcon
                                                        message={
                                                            canDiscard
                                                                ? 'Sẵn sàng chuyển túi vào khu Cách ly chờ hủy (LOCKED)'
                                                                : 'Vui lòng chọn ngăn tủ phân vùng Cách ly chờ hủy (DISPOSAL_HOLD)'
                                                        }
                                                    />
                                                    <Popconfirm
                                                        title="Xác nhận từ chối tái nhập và chuyển khu chờ hủy?"
                                                        description={`Túi máu ${inspection.barcode} sẽ giữ trạng thái LOCKED tại ngăn Cách ly chờ hủy.`}
                                                        okText="Xác nhận chuyển hủy"
                                                        cancelText="Hủy bỏ"
                                                        okButtonProps={{ danger: true, loading: processMutation.isPending }}
                                                        disabled={!canDiscard}
                                                        onConfirm={() => void handleProcess('DISCARD')}
                                                    >
                                                        <Button
                                                            type="primary"
                                                            danger
                                                            size="large"
                                                            icon={<CloseOutlined />}
                                                            loading={processMutation.isPending}
                                                            disabled={!canDiscard}
                                                        >
                                                            Xác nhận Chuyển hủy (DISCARD)
                                                        </Button>
                                                    </Popconfirm>
                                                </>
                                            )}

                                            {inspection.batchCode && !batch && (
                                                <Button
                                                    onClick={() => {
                                                        void refreshBatch(inspection.batchCode!, inspection.barcode)
                                                    }}
                                                >
                                                    Mở toàn bộ lô {inspection.batchCode}
                                                </Button>
                                            )}

                                            <Button
                                                icon={<ArrowLeftOutlined />}
                                                onClick={() => navigate('/inventory/returns')}
                                                disabled={processMutation.isPending}
                                            >
                                                Quay lại danh sách hoàn trả
                                            </Button>
                                        </>
                                    )}
                                </SectionCard>
                            </div>
                        )
                    )}
                </div>
            )}
        </PageContainer>
    )
}
