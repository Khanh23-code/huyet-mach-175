import { useCallback, useMemo, useState } from 'react'
import { Alert, Button, Checkbox, Empty, Input, Modal, Select, Table, Tag, message } from 'antd'
import type { ColumnsType } from 'antd/es/table'
import {
    CheckCircleOutlined,
    CloseCircleOutlined,
    DeleteOutlined,
    InfoCircleOutlined,
    PlusOutlined,
    PrinterOutlined,
    QrcodeOutlined,
    ReloadOutlined,
    RollbackOutlined,
} from '@ant-design/icons'
import { BarcodeScanBox, BarcodeSvg, BloodGroupTag, SectionCard, StatusPill } from '@/shared/components'
import { usePermission } from '@/features/auth/usePermission'
import { PERMISSIONS } from '@/config/permissions'
import { formatDateTime } from '@/shared/formatters/date'
import { parseApiError } from '@/services/apiError'
import { playScanBeep, printBatchLabelSlip } from '@/shared/utils/scanSound'
import {
    useCancelReturn,
    useCreateAndDispatchReturnBatch,
    useEligibleReturnBags,
    usePendingBloodReturns,
    useReturnBatches,
} from '../hooks'
import type {
    EligibleReturnBag,
    IneligibleReturnBag,
    PendingBloodReturnDto,
    ReturnBatchChecklistDto,
    ReturnBatchDto,
    ReturnBatchStatus,
} from '../types'
import './ClinicalReturnCreatePanel.css'

const PRESET_REASONS = [
    'Người bệnh hoãn phẫu thuật / thủ thuật',
    'Thay đổi phác đồ điều trị, chưa sử dụng',
    'Chỉ định dư so với nhu cầu thực tế',
    'Người bệnh chuyển khoa / chuyển viện trước khi truyền',
    'OTHER',
]

interface StagedReturnItem {
    bag: EligibleReturnBag
    reasonOption: string
    customReason: string
    checklist: ReturnBatchChecklistDto
}

function getBatchStatusBadge(status: ReturnBatchStatus): {
    label: string
    tone: 'info' | 'success' | 'warning' | 'danger' | 'primary'
} {
    switch (status) {
        case 'DISPATCHED':
            return { label: 'Đã xuất trả — Chờ BBNK nhận thùng', tone: 'warning' }
        case 'RECEIVED_AT_BBNK':
            return { label: 'BBNK đã nhận — Đang kiểm định', tone: 'info' }
        case 'COMPLETED':
            return { label: 'Đã hoàn tất kiểm định', tone: 'success' }
        case 'CANCELLED':
            return { label: 'Đã hủy', tone: 'danger' }
        default:
            return { label: 'Đang đóng gói', tone: 'primary' }
    }
}

export function ClinicalReturnCreatePanel() {
    const { can } = usePermission()
    const canEditReturns = can(PERMISSIONS.BLOOD_RETURN_EDIT)
    const canViewReturns = can(PERMISSIONS.BLOOD_RETURN_VIEW)

    const {
        data: returnBagPools,
        isLoading: isEligibleLoading,
        isFetching: isEligibleFetching,
        refetch: refetchEligible,
    } = useEligibleReturnBags()

    const {
        data: returnBatchesPage,
        isLoading: isBatchesLoading,
        isFetching: isBatchesFetching,
        refetch: refetchBatches,
    } = useReturnBatches({ pageNumber: 1, pageSize: 20 }, { enabled: canViewReturns })

    const {
        data: pendingReturnsPage,
        isLoading: isPendingReturnsLoading,
        isFetching: isPendingReturnsFetching,
        refetch: refetchReturns,
    } = usePendingBloodReturns({ pageNumber: 1, pageSize: 20 }, { enabled: canViewReturns })

    const createBatchMutation = useCreateAndDispatchReturnBatch()
    const cancelReturnMutation = useCancelReturn()

    const eligibleBags = useMemo(() => returnBagPools?.eligibleBags ?? [], [returnBagPools])
    const ineligibleBags = useMemo(() => returnBagPools?.ineligibleBags ?? [], [returnBagPools])

    const [stagedItems, setStagedItems] = useState<StagedReturnItem[]>([])
    const [quickSelectAllocationId, setQuickSelectAllocationId] = useState<string | undefined>()
    const [batchNotes, setBatchNotes] = useState('')
    const [scanError, setScanError] = useState<string | null>(null)
    const [submitError, setSubmitError] = useState<string | null>(null)
    const [createdBatchModal, setCreatedBatchModal] = useState<ReturnBatchDto | null>(null)

    const [cancellingReturn, setCancellingReturn] = useState<PendingBloodReturnDto | null>(null)
    const [cancelReason, setCancelReason] = useState('')

    const stagedBarcodeSet = useMemo(
        () => new Set(stagedItems.map((i) => i.bag.barcode.trim().toLowerCase())),
        [stagedItems],
    )

    const addBagToBatch = useCallback(
        (bag: EligibleReturnBag) => {
            const key = bag.barcode.trim().toLowerCase()
            if (stagedBarcodeSet.has(key)) {
                playScanBeep('error')
                const msg = `Túi máu ${bag.barcode} đã có trong danh sách lô hoàn trả.`
                setScanError(msg)
                message.warning(msg)
                return
            }

            setScanError(null)
            setSubmitError(null)
            setStagedItems((prev) => [
                ...prev,
                {
                    bag,
                    reasonOption: PRESET_REASONS[0],
                    customReason: '',
                    checklist: {
                        isUnusedFullVolume: false,
                        isBagIntact: false,
                        isLabelClear: false,
                        isStoredUnder30Mins: false,
                    },
                },
            ])
            playScanBeep('success')
            message.success(`Đã thêm túi ${bag.barcode} vào thùng hoàn trả`)
        },
        [stagedBarcodeSet],
    )

    const handleScanBag = useCallback(
        (rawBarcode: string) => {
            const code = rawBarcode.trim()
            if (!code) return
            const normalized = code.toLowerCase()

            if (stagedBarcodeSet.has(normalized)) {
                playScanBeep('error')
                const msg = `Túi máu ${code} đã có trong danh sách lô hoàn trả.`
                setScanError(msg)
                message.warning(msg)
                return
            }

            const eligibleMatch = eligibleBags.find((b) => b.barcode.trim().toLowerCase() === normalized)
            if (eligibleMatch) {
                addBagToBatch(eligibleMatch)
                return
            }

            const ineligibleMatch = ineligibleBags.find((b) => b.barcode.trim().toLowerCase() === normalized)
            playScanBeep('error')
            if (ineligibleMatch) {
                const msg = `Túi ${ineligibleMatch.barcode} không đủ điều kiện hoàn trả: ${ineligibleMatch.ineligibleReason}`
                setScanError(msg)
                message.error(msg)
                return
            }

            const msg = `Không tìm thấy túi máu "${code}" đang cấp phát thuộc khoa của bạn.`
            setScanError(msg)
            message.error(msg)
        },
        [addBagToBatch, eligibleBags, ineligibleBags, stagedBarcodeSet],
    )

    const handleQuickAddBag = () => {
        if (!quickSelectAllocationId) return
        const found = eligibleBags.find((b) => b.allocationId === quickSelectAllocationId)
        if (!found) return
        addBagToBatch(found)
        setQuickSelectAllocationId(undefined)
    }

    const updateStagedItem = useCallback(
        (barcode: string, updater: (item: StagedReturnItem) => StagedReturnItem) => {
            const key = barcode.trim().toLowerCase()
            setStagedItems((prev) =>
                prev.map((item) => (item.bag.barcode.trim().toLowerCase() === key ? updater(item) : item)),
            )
        },
        [],
    )

    const removeStagedItem = useCallback((barcode: string) => {
        const key = barcode.trim().toLowerCase()
        setStagedItems((prev) => prev.filter((item) => item.bag.barcode.trim().toLowerCase() !== key))
    }, [])

    const resolveItemReason = (item: StagedReturnItem) =>
        item.reasonOption === 'OTHER' ? item.customReason.trim() : item.reasonOption.trim()

    const handleSubmitBatch = async () => {
        if (createBatchMutation.isPending) return
        setSubmitError(null)

        if (!canEditReturns) {
            setSubmitError('Tài khoản của bạn chưa có quyền lập lô hoàn trả.')
            return
        }

        if (stagedItems.length === 0) {
            message.warning('Vui lòng quét ít nhất 1 túi máu vào lô hoàn trả.')
            return
        }

        for (const item of stagedItems) {
            const reason = resolveItemReason(item)
            if (!reason) {
                message.warning(`Vui lòng nhập lý do hoàn trả cho túi ${item.bag.barcode}.`)
                return
            }
            if (reason.length > 255) {
                message.warning(`Lý do hoàn trả của túi ${item.bag.barcode} không được vượt quá 255 ký tự.`)
                return
            }
        }

        try {
            const batch = await createBatchMutation.mutateAsync({
                notes: batchNotes.trim() || undefined,
                items: stagedItems.map((item) => ({
                    bagCode: item.bag.barcode,
                    returnReason: resolveItemReason(item),
                    checklist: item.checklist,
                })),
            })
            playScanBeep('success')
            setCreatedBatchModal(batch)
            setStagedItems([])
            setBatchNotes('')
            void refetchEligible()
            if (canViewReturns) {
                void refetchBatches()
                void refetchReturns()
            }
        } catch (err) {
            playScanBeep('error')
            setSubmitError(parseApiError(err).message)
        }
    }

    const handlePrintReturnBatchSlip = (batch: ReturnBatchDto) => {
        printBatchLabelSlip({
            title: 'PHIẾU XUẤT TRẢ LÔ MÁU VỀ NGÂN HÀNG MÁU',
            batchCode: batch.batchCode,
            metaRows: [
                { label: 'Mã Lô Hoàn trả', value: batch.batchCode },
                { label: 'Khoa gửi trả', value: batch.departmentName || 'Khoa Lâm sàng' },
                { label: 'Người đóng lô', value: batch.dispatchedByName || batch.createdByName || 'Điều dưỡng' },
                { label: 'Thời gian xuất trả', value: formatDateTime(batch.dispatchedAt || batch.createdAt) },
                { label: 'Số lượng túi', value: `${batch.totalItems} túi máu` },
                ...(batch.notes ? [{ label: 'Ghi chú', value: batch.notes }] : []),
            ],
            items: batch.items.map((i) => ({
                barcode: i.barcode,
                detail: `${i.componentName} (${i.bloodType}) · ${i.volumeMl} ml · NB ${i.patientName} (${i.patientCode})`,
                extra: i.returnReason,
            })),
        })
    }

    const handleConfirmCancelReturn = useCallback(async () => {
        if (!cancellingReturn || cancelReturnMutation.isPending) return

        const targetId = cancellingReturn.returnId
        try {
            await cancelReturnMutation.mutateAsync({
                returnId: targetId,
                data: {
                    cancelReason: cancelReason.trim() || undefined,
                },
            })
            setCancellingReturn(null)
            setCancelReason('')
            void refetchEligible()
            if (canViewReturns) {
                void refetchBatches()
                void refetchReturns()
            }
        } catch {
            // Đã hiển thị toast lỗi ở hook useCancelReturn
        }
    }, [cancelReason, cancelReturnMutation, cancellingReturn, canViewReturns, refetchBatches, refetchEligible, refetchReturns])

    const selectOptions = useMemo(() => {
        return eligibleBags
            .filter((b) => !stagedBarcodeSet.has(b.barcode.trim().toLowerCase()))
            .map((b) => ({
                value: b.allocationId,
                label: `${b.barcode} - ${b.componentName} (${b.bloodType}, ${b.volumeMl}ml) — ${b.patientName} [${b.requestCode}]`,
            }))
    }, [eligibleBags, stagedBarcodeSet])

    const stagedColumns: ColumnsType<StagedReturnItem> = useMemo(
        () => [
            {
                title: 'TÚI MÁU',
                key: 'bag',
                width: 220,
                render: (_, row) => (
                    <div>
                        <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
                            <code className="handover-barcode">{row.bag.barcode}</code>
                            <BloodGroupTag value={row.bag.bloodType} size="sm" />
                        </div>
                        <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)', marginTop: 2 }}>
                            {row.bag.componentName} ({row.bag.volumeMl} ml) · {row.bag.patientName} ({row.bag.requestCode})
                        </div>
                    </div>
                ),
            },
            {
                title: 'LÝ DO HOÀN TRẢ',
                key: 'reason',
                width: 300,
                render: (_, row) => (
                    <div style={{ display: 'grid', gap: 6 }}>
                        <Select
                            size="small"
                            value={row.reasonOption}
                            options={PRESET_REASONS.map((r) => ({
                                value: r,
                                label: r === 'OTHER' ? 'Lý do khác (nhập cụ thể)...' : r,
                            }))}
                            onChange={(val) =>
                                updateStagedItem(row.bag.barcode, (it) => ({ ...it, reasonOption: val }))
                            }
                        />
                        {row.reasonOption === 'OTHER' && (
                            <Input
                                size="small"
                                maxLength={255}
                                placeholder="Nhập chi tiết lý do trả..."
                                value={row.customReason}
                                onChange={(e) =>
                                    updateStagedItem(row.bag.barcode, (it) => ({
                                        ...it,
                                        customReason: e.target.value,
                                    }))
                                }
                            />
                        )}
                    </div>
                ),
            },
            {
                title: 'KIỂM TRA BẢO QUẢN (4 TIÊU CHÍ)',
                key: 'checklist',
                render: (_, row) => {
                    const allOk =
                        row.checklist.isUnusedFullVolume &&
                        row.checklist.isBagIntact &&
                        row.checklist.isLabelClear &&
                        row.checklist.isStoredUnder30Mins
                    return (
                        <div style={{ display: 'grid', gap: 4 }}>
                            <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '4px 10px' }}>
                                <Checkbox
                                    checked={row.checklist.isUnusedFullVolume}
                                    onChange={(e) =>
                                        updateStagedItem(row.bag.barcode, (it) => ({
                                            ...it,
                                            checklist: { ...it.checklist, isUnusedFullVolume: e.target.checked },
                                        }))
                                    }
                                >
                                    Chưa dùng, đủ thể tích
                                </Checkbox>
                                <Checkbox
                                    checked={row.checklist.isBagIntact}
                                    onChange={(e) =>
                                        updateStagedItem(row.bag.barcode, (it) => ({
                                            ...it,
                                            checklist: { ...it.checklist, isBagIntact: e.target.checked },
                                        }))
                                    }
                                >
                                    Túi nguyên vẹn
                                </Checkbox>
                                <Checkbox
                                    checked={row.checklist.isLabelClear}
                                    onChange={(e) =>
                                        updateStagedItem(row.bag.barcode, (it) => ({
                                            ...it,
                                            checklist: { ...it.checklist, isLabelClear: e.target.checked },
                                        }))
                                    }
                                >
                                    Nhãn rõ ràng
                                </Checkbox>
                                <Checkbox
                                    checked={row.checklist.isStoredUnder30Mins}
                                    onChange={(e) =>
                                        updateStagedItem(row.bag.barcode, (it) => ({
                                            ...it,
                                            checklist: { ...it.checklist, isStoredUnder30Mins: e.target.checked },
                                        }))
                                    }
                                >
                                    Ngoài tủ &lt; 30 phút
                                </Checkbox>
                            </div>
                            {!allOk && (
                                <Tag color="warning" style={{ width: 'fit-content', margin: 0 }}>
                                    Không đủ 4 tiêu chí — BBNK sẽ gắn cờ tiêu hủy
                                </Tag>
                            )}
                        </div>
                    )
                },
            },
            {
                title: 'XÓA',
                key: 'remove',
                width: 70,
                align: 'center',
                render: (_, row) => (
                    <Button
                        type="text"
                        danger
                        icon={<DeleteOutlined />}
                        onClick={() => removeStagedItem(row.bag.barcode)}
                    />
                ),
            },
        ],
        [removeStagedItem, updateStagedItem],
    )

    const batchHistoryColumns: ColumnsType<ReturnBatchDto> = useMemo(
        () => [
            {
                title: 'MÃ LÔ HOÀN TRẢ',
                dataIndex: 'batchCode',
                key: 'batchCode',
                render: (code: string) => <code className="handover-barcode">{code}</code>,
            },
            {
                title: 'SỐ TÚI',
                key: 'counts',
                render: (_, b) => (
                    <span>
                        <strong>{b.totalItems}</strong> túi ({b.pendingInspectionCount} chờ kiểm định)
                    </span>
                ),
            },
            {
                title: 'TRẠNG THÁI LÔ',
                dataIndex: 'status',
                key: 'status',
                render: (st: ReturnBatchStatus) => {
                    const badge = getBatchStatusBadge(st)
                    return <StatusPill tone={badge.tone}>{badge.label}</StatusPill>
                },
            },
            {
                title: 'THỜI GIAN XUẤT / NHẬN',
                key: 'times',
                render: (_, b) => (
                    <div style={{ fontSize: 'var(--text-xs)' }}>
                        <div>Xuất: {formatDateTime(b.dispatchedAt || b.createdAt)}</div>
                        {b.receivedAt && <div style={{ color: 'var(--c-success)' }}>BBNK nhận: {formatDateTime(b.receivedAt)}</div>}
                    </div>
                ),
            },
            {
                title: 'THAO TÁC',
                key: 'actions',
                align: 'right',
                render: (_, b) => (
                    <Button
                        size="small"
                        icon={<QrcodeOutlined />}
                        onClick={() => setCreatedBatchModal(b)}
                    >
                        Mã vạch lô
                    </Button>
                ),
            },
        ],
        [],
    )

    const returnColumns: ColumnsType<PendingBloodReturnDto> = useMemo(
        () => [
            {
                title: 'MÃ PHIẾU / LÔ / TÚI MÁU',
                key: 'info',
                render: (_, r) => (
                    <div>
                        <strong>{r.returnCode}</strong>
                        {r.batchCode && (
                            <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-primary)', fontWeight: 600 }}>
                                Lô: {r.batchCode}
                            </div>
                        )}
                        <div>
                            <code className="handover-barcode">{r.barcode}</code>
                        </div>
                    </div>
                ),
            },
            {
                title: 'NGƯỜI BỆNH',
                key: 'patient',
                render: (_, r) => (
                    <div>
                        <div>
                            <strong>{r.patientName}</strong> ({r.patientCode})
                        </div>
                        <div style={{ color: 'var(--c-text-muted)', fontSize: 'var(--text-xs)' }}>
                            Phiếu yêu cầu: {r.requestCode}
                        </div>
                    </div>
                ),
            },
            {
                title: 'CHẾ PHẨM',
                key: 'product',
                render: (_, r) => (
                    <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'flex-start', gap: 4 }}>
                        <div>
                            {r.componentName} ({r.volumeMl} ml)
                        </div>
                        <BloodGroupTag value={r.bloodType} size="sm" />
                    </div>
                ),
            },
            {
                title: 'LÝ DO HOÀN TRẢ',
                dataIndex: 'returnReason',
                key: 'returnReason',
                render: (text) => <span style={{ color: 'var(--c-text-secondary)' }}>{text}</span>,
            },
            {
                title: 'TRẠNG THÁI XỬ LÝ',
                dataIndex: 'finalAction',
                key: 'status',
                align: 'center',
                render: (action, r) => (
                    <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', gap: 4 }}>
                        <StatusPill tone="info">
                            {action === 'PENDING_INSPECTION' ? 'Chờ Ngân hàng máu kiểm định' : action}
                        </StatusPill>
                        {(r.requiresMandatoryDiscard || (r.clinicalChecklistWarnings?.length ?? 0) > 0) && (
                            <Tag color="warning" style={{ margin: 0 }}>
                                Gắn cờ bắt buộc tiêu hủy
                            </Tag>
                        )}
                    </div>
                ),
            },
            {
                title: 'THỜI GIAN LẬP',
                dataIndex: 'processedAt',
                key: 'processedAt',
                render: (val) => formatDateTime(val),
            },
            ...(canEditReturns
                ? [
                      {
                          title: 'THAO TÁC',
                          key: 'actions',
                          align: 'right' as const,
                          render: (_: unknown, r: PendingBloodReturnDto) => {
                              const isBatchLocked =
                                  r.batchStatus === 'DISPATCHED' ||
                                  r.batchStatus === 'RECEIVED_AT_BBNK' ||
                                  r.batchStatus === 'COMPLETED'
                              return r.finalAction === 'PENDING_INSPECTION' && !isBatchLocked ? (
                                  <Button
                                      danger
                                      size="small"
                                      icon={<CloseCircleOutlined />}
                                      onClick={() => {
                                          setCancellingReturn(r)
                                          setCancelReason('')
                                      }}
                                  >
                                      Hủy phiếu
                                  </Button>
                              ) : (
                                  <span style={{ color: 'var(--c-text-muted)' }}>—</span>
                              )
                          },
                      },
                  ]
                : []),
        ],
        [canEditReturns],
    )

    const ineligibleColumns: ColumnsType<IneligibleReturnBag> = useMemo(
        () => [
            {
                title: 'MÃ TÚI',
                dataIndex: 'barcode',
                key: 'barcode',
                render: (code) => <code className="handover-barcode">{code}</code>,
            },
            {
                title: 'PHIẾU / NGƯỜI BỆNH',
                key: 'patient',
                render: (_, r) => (
                    <span>
                        {r.requestCode} - {r.patientName} ({r.patientCode})
                    </span>
                ),
            },
            {
                title: 'TRẠNG THÁI TÚI',
                key: 'bagStatus',
                render: (_, r) => (
                    <StatusPill tone="neutral" dot={false}>
                        {r.bagStatus || r.allocationStatus}
                    </StatusPill>
                ),
            },
            {
                title: 'LÝ DO KHÔNG ĐỦ ĐIỀU KIỆN',
                dataIndex: 'ineligibleReason',
                key: 'reason',
                render: (text) => (
                    <span style={{ color: 'var(--c-danger)', fontSize: 'var(--text-sm)' }}>{text}</span>
                ),
            },
        ],
        [],
    )

    return (
        <div style={{ display: 'grid', gap: 'var(--page-gap)' }}>
            <SectionCard
                title="Đóng gói Lô hoàn trả gửi về Ngân hàng máu"
                extra={
                    <Button
                        icon={<ReloadOutlined />}
                        loading={isEligibleLoading || isEligibleFetching}
                        onClick={() => {
                            void refetchEligible()
                            if (canViewReturns) {
                                void refetchBatches()
                                void refetchReturns()
                            }
                        }}
                    >
                        Làm mới danh sách túi
                    </Button>
                }
            >
                <Alert
                    type="info"
                    showIcon
                    icon={<InfoCircleOutlined />}
                    style={{ marginBottom: 18 }}
                    message="Quy trình đóng gói Lô hoàn trả (Bước 1 - Lâm sàng)"
                    description="Quét liên tiếp từng túi máu chưa sử dụng bỏ vào thùng hoàn trả, chọn lý do trả cho từng túi, sau đó bấm 'Chốt hoàn trả & Sinh mã lô' để tạo mã barcode lô (LOT-RT-...) dán lên thùng gửi về BBNK."
                />

                <div style={{ display: 'grid', gap: 16 }}>
                    <BarcodeScanBox
                        title={`Quét từng túi máu vào lô hoàn trả (${eligibleBags.length} túi đủ điều kiện)`}
                        description="Bắn barcode từng túi máu chưa sử dụng thuộc khoa để thêm vào danh sách lô hoàn trả bên dưới."
                        placeholder="Quét hoặc nhập mã barcode túi máu hoàn trả..."
                        submitLabel="Thêm vào lô trả"
                        loading={isEligibleLoading}
                        errorMessage={scanError}
                        onClearError={() => setScanError(null)}
                        onScan={handleScanBag}
                        clearOnSuccess
                    />

                    <div style={{ display: 'flex', gap: 8, alignItems: 'center', flexWrap: 'wrap' }}>
                        <Select
                            style={{ flex: '1 1 320px' }}
                            showSearch
                            allowClear
                            optionFilterProp="label"
                            placeholder="Hoặc chọn nhanh túi máu đủ điều kiện từ danh sách..."
                            loading={isEligibleLoading}
                            value={quickSelectAllocationId}
                            onChange={setQuickSelectAllocationId}
                            options={selectOptions}
                        />
                        <Button
                            icon={<PlusOutlined />}
                            disabled={!quickSelectAllocationId}
                            onClick={handleQuickAddBag}
                        >
                            Thêm vào danh sách lô
                        </Button>
                    </div>

                    {stagedItems.length > 0 ? (
                        <div style={{ display: 'grid', gap: 12 }}>
                            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                                <strong>Danh sách túi máu trong thùng hoàn trả ({stagedItems.length} túi)</strong>
                                <Button size="small" onClick={() => setStagedItems([])} disabled={createBatchMutation.isPending}>
                                    Xóa danh sách
                                </Button>
                            </div>

                            <Table<StagedReturnItem>
                                rowKey={(r) => r.bag.allocationId}
                                columns={stagedColumns}
                                dataSource={stagedItems}
                                pagination={false}
                                size="small"
                            />

                            <div>
                                <div style={{ fontWeight: 600, fontSize: 'var(--text-sm)', marginBottom: 6 }}>
                                    Ghi chú lô hoàn trả (không bắt buộc)
                                </div>
                                <Input
                                    maxLength={500}
                                    placeholder="Ví dụ: Thùng lạnh số 2, điều dưỡng trực bàn giao..."
                                    value={batchNotes}
                                    onChange={(e) => setBatchNotes(e.target.value)}
                                />
                            </div>
                        </div>
                    ) : (
                        <Empty
                            image={Empty.PRESENTED_IMAGE_SIMPLE}
                            description="Chưa có túi máu nào trong danh sách lô hoàn trả. Hãy quét hoặc chọn túi ở trên."
                        />
                    )}

                    {submitError && (
                        <Alert
                            type="error"
                            showIcon
                            closable
                            onClose={() => setSubmitError(null)}
                            message="Không thể chốt lô hoàn trả"
                            description={submitError}
                        />
                    )}

                    <div className="clin-ret-actions">
                        <Button
                            onClick={() => {
                                setStagedItems([])
                                setBatchNotes('')
                                setSubmitError(null)
                            }}
                            disabled={createBatchMutation.isPending || stagedItems.length === 0}
                        >
                            Hủy danh sách
                        </Button>
                        <Button
                            type="primary"
                            size="large"
                            icon={<RollbackOutlined />}
                            loading={createBatchMutation.isPending}
                            disabled={!canEditReturns || stagedItems.length === 0 || createBatchMutation.isPending}
                            onClick={() => void handleSubmitBatch()}
                        >
                            Chốt hoàn trả &amp; Sinh mã lô ({stagedItems.length} túi)
                        </Button>
                    </div>
                </div>
            </SectionCard>

            <SectionCard
                title="Lô hoàn trả đã xuất gửi về BBNK"
                extra={
                    <StatusPill tone="info" dot={false}>
                        {returnBatchesPage?.totalCount || 0} lô
                    </StatusPill>
                }
                noPadding
            >
                <Table<ReturnBatchDto>
                    columns={batchHistoryColumns}
                    dataSource={returnBatchesPage?.items || []}
                    rowKey="batchId"
                    loading={isBatchesLoading || isBatchesFetching}
                    pagination={{
                        pageSize: 10,
                        total: returnBatchesPage?.totalCount || 0,
                    }}
                    locale={{
                        emptyText: (
                            <Empty
                                description="Chưa có lô hoàn trả nào được xuất gửi về Ngân hàng máu."
                                style={{ padding: 20 }}
                            />
                        ),
                    }}
                />
            </SectionCard>

            {ineligibleBags.length > 0 && (
                <SectionCard
                    title="Túi máu không đủ điều kiện hoàn trả (bị khóa chọn)"
                    extra={
                        <StatusPill tone="neutral" dot={false}>
                            {ineligibleBags.length} túi
                        </StatusPill>
                    }
                    noPadding
                >
                    <Table
                        columns={ineligibleColumns}
                        dataSource={ineligibleBags}
                        rowKey="allocationId"
                        pagination={false}
                        size="small"
                    />
                </SectionCard>
            )}

            <SectionCard
                title="Chi tiết túi hoàn trả đang chờ Ngân hàng máu kiểm định"
                extra={
                    <StatusPill tone="warning" dot={false}>
                        {pendingReturnsPage?.totalCount || 0} túi đang chờ
                    </StatusPill>
                }
                noPadding
            >
                <Table
                    columns={returnColumns}
                    dataSource={pendingReturnsPage?.items || []}
                    rowKey="returnId"
                    loading={isPendingReturnsLoading || isPendingReturnsFetching}
                    pagination={{
                        pageSize: 10,
                        total: pendingReturnsPage?.totalCount || 0,
                    }}
                    locale={{
                        emptyText: (
                            <Empty
                                description="Chưa có túi hoàn trả nào của khoa đang chờ kiểm định."
                                style={{ padding: 20 }}
                            />
                        ),
                    }}
                />
            </SectionCard>

            <Modal
                title={`Lô hoàn trả đã chốt — ${createdBatchModal?.batchCode || ''}`}
                open={Boolean(createdBatchModal)}
                width={660}
                onCancel={() => setCreatedBatchModal(null)}
                footer={[
                    <Button key="close" onClick={() => setCreatedBatchModal(null)}>
                        Đóng
                    </Button>,
                    <Button
                        key="print"
                        type="primary"
                        icon={<PrinterOutlined />}
                        onClick={() => createdBatchModal && handlePrintReturnBatchSlip(createdBatchModal)}
                    >
                        In nhãn mã lô hoàn trả
                    </Button>,
                ]}
            >
                {createdBatchModal && (
                    <div style={{ display: 'grid', gap: 16 }}>
                        <Alert
                            type="success"
                            showIcon
                            icon={<CheckCircleOutlined />}
                            message={`Đã chốt lô hoàn trả ${createdBatchModal.batchCode} (${createdBatchModal.totalItems} túi)`}
                            description="Vui lòng in hoặc ghi mã barcode lô dưới đây dán lên thùng lạnh gửi về Ngân hàng máu. KTV BBNK sẽ quét mã lô này 1 lần để nhận thùng."
                        />

                        <div style={{ textAlign: 'center', padding: 16, border: '1px dashed var(--c-border)', borderRadius: 10 }}>
                            <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)', marginBottom: 6 }}>
                                MÃ BARCODE LÔ HOÀN TRẢ (DÁN LÊN THÙNG)
                            </div>
                            <div style={{ maxWidth: 320, margin: '0 auto' }}>
                                <BarcodeSvg value={createdBatchModal.batchCode} height={70} />
                            </div>
                            <div className="handover-code-mono" style={{ fontSize: 18, marginTop: 6 }}>
                                {createdBatchModal.batchCode}
                            </div>
                        </div>

                        <Table
                            size="small"
                            rowKey="returnId"
                            pagination={false}
                            dataSource={createdBatchModal.items}
                            columns={[
                                {
                                    title: 'MÃ TÚI',
                                    dataIndex: 'barcode',
                                    render: (v: string) => <code className="handover-barcode">{v}</code>,
                                },
                                {
                                    title: 'CHẾ PHẨM / NHÓM',
                                    render: (_, r) => (
                                        <span>
                                            {r.componentName} ({r.volumeMl}ml) · <BloodGroupTag value={r.bloodType} size="sm" />
                                        </span>
                                    ),
                                },
                                {
                                    title: 'LÝ DO TRẢ',
                                    dataIndex: 'returnReason',
                                },
                            ]}
                        />
                    </div>
                )}
            </Modal>

            <Modal
                title={
                    cancellingReturn
                        ? `Hủy phiếu hoàn trả ${cancellingReturn.returnCode} (${cancellingReturn.barcode})`
                        : 'Hủy phiếu hoàn trả'
                }
                open={Boolean(cancellingReturn)}
                onCancel={() => {
                    if (cancelReturnMutation.isPending) return
                    setCancellingReturn(null)
                    setCancelReason('')
                }}
                onOk={() => void handleConfirmCancelReturn()}
                okText="Xác nhận hủy phiếu"
                okButtonProps={{ danger: true, loading: cancelReturnMutation.isPending }}
                cancelText="Đóng"
                cancelButtonProps={{ disabled: cancelReturnMutation.isPending }}
                destroyOnHidden
            >
                {cancellingReturn && (
                    <div style={{ display: 'grid', gap: 12, paddingTop: 6 }}>
                        <Alert
                            type="warning"
                            showIcon
                            message="Túi máu sẽ được mở khóa và khôi phục về trạng thái đã xuất kho"
                            description={`Phiếu ${cancellingReturn.returnCode} của NB ${cancellingReturn.patientName} (${cancellingReturn.patientCode}) sẽ bị hủy trước khi Ngân hàng máu kiểm định.`}
                        />
                        <div>
                            <div style={{ fontWeight: 600, fontSize: 'var(--text-sm)', marginBottom: 6 }}>
                                Lý do hủy phiếu (không bắt buộc)
                            </div>
                            <Input.TextArea
                                rows={3}
                                maxLength={255}
                                showCount
                                placeholder="Ví dụ: Chọn nhầm túi máu hoàn trả / bác sĩ chỉ định giữ lại truyền tiếp..."
                                value={cancelReason}
                                onChange={(e) => setCancelReason(e.target.value)}
                                disabled={cancelReturnMutation.isPending}
                            />
                        </div>
                    </div>
                )}
            </Modal>
        </div>
    )
}
