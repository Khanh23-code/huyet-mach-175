import { useCallback, useMemo, useState } from 'react'
import { App, Button, Empty, Input, Table, Tabs, Tag } from 'antd'
import type { ColumnsType } from 'antd/es/table'
import {
    CheckCircleOutlined,
    InboxOutlined,
    ReloadOutlined,
    RightOutlined,
    ScanOutlined,
} from '@ant-design/icons'
import { useNavigate } from 'react-router-dom'
import { usePermission } from '@/features/auth/usePermission'
import { PERMISSIONS } from '@/config/permissions'
import { parseApiError } from '@/services/apiError'
import { formatDateTime } from '@/shared/formatters/date'
import { formatMl } from '@/shared/utils/volumePolicy'
import { playScanBeep } from '@/shared/utils/scanSound'
import {
    BarcodeScanBox,
    BarcodeSvg,
    BloodGroupTag,
    PageContainer,
    PageHeader,
    SectionCard,
    StatusPill,
} from '@/shared/components'
import { returnsApi } from '../returnsApi'
import { usePendingReturns, useReceiveReturnBatch, useReturnBatches } from '../returnsHooks'
import type { ReturnBatchDto, ReturnBatchItemDto, ReturnBatchStatus } from '../returnsTypes'
import '@/shared/styles/HandoverLayout.css'
import './ReturnPages.css'

function getBatchStatusBadge(status: ReturnBatchStatus): {
    label: string
    tone: 'info' | 'success' | 'warning' | 'danger' | 'primary'
} {
    switch (status) {
        case 'DISPATCHED':
            return { label: 'Chờ BBNK xác nhận nhận lô', tone: 'warning' }
        case 'RECEIVED_AT_BBNK':
            return { label: 'Đã nhận lô — Chờ kiểm định từng túi', tone: 'info' }
        case 'COMPLETED':
            return { label: 'Đã hoàn tất kiểm định', tone: 'success' }
        case 'CANCELLED':
            return { label: 'Đã hủy', tone: 'danger' }
        default:
            return { label: 'Đang chuẩn bị', tone: 'primary' }
    }
}

export default function ReturnScanPage() {
    const { message } = App.useApp()
    const navigate = useNavigate()
    const { can } = usePermission()
    const canApprove = can(PERMISSIONS.BLOOD_RETURN_APPROVE)

    const {
        data: batchesPage,
        isLoading: isBatchesLoading,
        isFetching: isBatchesFetching,
        refetch: refetchBatches,
    } = useReturnBatches({ pageNumber: 1, pageSize: 20 })

    const {
        data: pendingPage,
        isLoading: isPendingLoading,
        isFetching: isPendingFetching,
        refetch: refetchPending,
    } = usePendingReturns({ pageNumber: 1, pageSize: 20 })

    const receiveBatchMutation = useReceiveReturnBatch()

    const [scanning, setScanning] = useState(false)
    const [errorMsg, setErrorMsg] = useState<string | null>(null)
    const [scannedBatch, setScannedBatch] = useState<ReturnBatchDto | null>(null)
    const [receiveNotes, setReceiveNotes] = useState('')

    const handleScan = useCallback(
        async (rawCode: string) => {
            const code = rawCode.trim()
            if (!code) return

            if (!canApprove) {
                const msg = 'Tài khoản của bạn chưa có quyền tiếp nhận / kiểm định hoàn trả.'
                setErrorMsg(msg)
                message.error(msg)
                return
            }

            setScanning(true)
            setErrorMsg(null)

            try {
                // Ưu tiên tra cứu theo mã Lô hoàn trả (LOT-RT-...)
                if (/^LOT-RT-/i.test(code)) {
                    const batch = await returnsApi.getBatchByCode(code)
                    playScanBeep('success')
                    setScannedBatch(batch)
                    message.success(`Đã tải lô hoàn trả ${batch.batchCode} (${batch.totalItems} túi máu).`)
                    return
                }

                // Thử gọi getBatchByCode trước, nếu không phải mã lô thì fallback scan túi lẻ
                try {
                    const batch = await returnsApi.getBatchByCode(code)
                    playScanBeep('success')
                    setScannedBatch(batch)
                    message.success(`Đã tải lô hoàn trả ${batch.batchCode} (${batch.totalItems} túi máu).`)
                    return
                } catch {
                    const inspection = await returnsApi.scan(code)
                    if (inspection.batchCode) {
                        const batch = await returnsApi.getBatchByCode(inspection.batchCode)
                        playScanBeep('success')
                        setScannedBatch(batch)
                        message.success(`Túi ${inspection.barcode} thuộc lô ${batch.batchCode}.`)
                        return
                    }

                    if (inspection.finalAction !== 'PENDING_INSPECTION') {
                        playScanBeep('error')
                        const msg = `Phiếu hoàn trả ${inspection.returnCode} của túi ${inspection.barcode} đã được xử lý trước đó.`
                        setErrorMsg(msg)
                        message.warning(msg)
                        return
                    }

                    if (inspection.bagStatus !== 'LOCKED') {
                        playScanBeep('error')
                        const msg = `Túi máu ${inspection.barcode} hiện không ở trạng thái tạm khóa chờ kiểm định.`
                        setErrorMsg(msg)
                        message.error(msg)
                        return
                    }

                    playScanBeep('success')
                    navigate(`/inventory/returns/${encodeURIComponent(inspection.barcode)}`, {
                        state: { inspection },
                    })
                }
            } catch (err) {
                playScanBeep('error')
                const msg = parseApiError(err).message
                setErrorMsg(msg)
                message.error(msg)
            } finally {
                setScanning(false)
            }
        },
        [canApprove, message, navigate],
    )

    const handleConfirmReceiveBatch = async () => {
        if (!scannedBatch || !canApprove || receiveBatchMutation.isPending) return
        try {
            const received = await receiveBatchMutation.mutateAsync({
                batchCode: scannedBatch.batchCode,
                body: receiveNotes.trim() ? { notes: receiveNotes.trim() } : undefined,
            })
            playScanBeep('success')
            setScannedBatch(received)
            setReceiveNotes('')
            message.success(`Đã xác nhận nhận lô hoàn trả ${received.batchCode}! Chuyển sang kiểm định từng túi.`)
            void refetchBatches()
            void refetchPending()
            navigate(`/inventory/returns/${encodeURIComponent(received.batchCode)}`, {
                state: { batch: received },
            })
        } catch (err) {
            playScanBeep('error')
            message.error(parseApiError(err).message)
        }
    }

    const batchItems = useMemo(() => batchesPage?.items || [], [batchesPage])
    const pendingItems = useMemo(() => pendingPage?.items || [], [pendingPage])
    const awaitingReceiptCount = useMemo(
        () => batchItems.filter((b) => b.status === 'DISPATCHED').length,
        [batchItems],
    )

    const scannedBatchColumns: ColumnsType<ReturnBatchItemDto> = useMemo(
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
                title: 'LÝ DO HOÀN TRẢ',
                dataIndex: 'returnReason',
                key: 'reason',
                render: (v: string, r) => (
                    <div>
                        <div>{v}</div>
                        {r.requiresMandatoryDiscard && (
                            <Tag color="error" style={{ marginTop: 2 }}>
                                Bắt buộc tiêu hủy
                            </Tag>
                        )}
                    </div>
                ),
            },
        ],
        [],
    )

    return (
        <PageContainer>
            <PageHeader
                breadcrumb={[{ title: 'Túi máu & Kho' }, { title: 'Tiếp nhận hoàn trả' }]}
                title="Tiếp nhận Lô & Kiểm định Hoàn trả"
                subtitle="Quét 1 lần mã barcode lô hoàn trả (LOT-RT-...) để nhận thùng từ Lâm sàng, sau đó kiểm định từng túi (Tái nhập kho sạch hoặc Chuyển hủy)."
                extra={
                    <StatusPill
                        tone={awaitingReceiptCount > 0 ? 'warning' : pendingPage?.totalCount ? 'info' : 'primary'}
                        pulse={awaitingReceiptCount > 0}
                    >
                        {awaitingReceiptCount > 0
                            ? `${awaitingReceiptCount} lô chờ nhận thùng`
                            : pendingPage?.totalCount
                              ? `${pendingPage.totalCount} túi chờ kiểm định`
                              : 'Sẵn sàng tiếp nhận trả'}
                    </StatusPill>
                }
            />

            <div className="return-scan-grid">
                <SectionCard
                    title="Quét mã Lô hoàn trả (Bước 2 - BBNK nhận thùng)"
                    subtitle="Quét 1 lần mã barcode LOT-RT-... dán trên thùng hoàn trả từ Lâm sàng để đối chiếu số túi và chốt nhận bàn giao."
                >
                    <div style={{ display: 'grid', gap: 16 }}>
                        <BarcodeScanBox
                            title="Quét mã barcode Lô hoàn trả"
                            description="Đưa máy quét vào mã vạch lô hoàn trả trên thùng (LOT-RT-yyyyMMdd-XXXX) hoặc nhập mã túi lẻ."
                            placeholder="Quét hoặc nhập mã lô LOT-RT-... (hoặc barcode túi)..."
                            submitLabel="Tra cứu lô"
                            loading={scanning}
                            errorMessage={errorMsg}
                            onClearError={() => setErrorMsg(null)}
                            onScan={handleScan}
                        />

                        {scannedBatch && (
                            <div className="handover-detail-box" style={{ borderColor: 'var(--c-primary)', gap: 14 }}>
                                <div className="handover-detail-box__header">
                                    <div>
                                        <div className="handover-detail-box__eyebrow">Lô hoàn trả từ Lâm sàng</div>
                                        <div className="handover-detail-box__code">{scannedBatch.batchCode}</div>
                                    </div>
                                    <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
                                        <div style={{ width: 170 }}>
                                            <BarcodeSvg value={scannedBatch.batchCode} height={42} />
                                        </div>
                                        <StatusPill tone={getBatchStatusBadge(scannedBatch.status).tone}>
                                            {getBatchStatusBadge(scannedBatch.status).label}
                                        </StatusPill>
                                    </div>
                                </div>

                                <div className="handover-detail-grid">
                                    <div className="handover-kv">
                                        <span>Khoa gửi trả</span>
                                        <strong>{scannedBatch.departmentName}</strong>
                                    </div>
                                    <div className="handover-kv">
                                        <span>Người gửi / Thời gian xuất</span>
                                        <strong>
                                            {scannedBatch.dispatchedByName || 'Điều dưỡng'} -{' '}
                                            {formatDateTime(scannedBatch.dispatchedAt || scannedBatch.createdAt)}
                                        </strong>
                                    </div>
                                    <div className="handover-kv">
                                        <span>Tổng số túi / Thể tích</span>
                                        <strong>
                                            {scannedBatch.totalItems} túi máu (
                                            {formatMl(
                                                scannedBatch.totalVolumeMl ??
                                                    scannedBatch.items.reduce((s, i) => s + i.volumeMl, 0),
                                            )}
                                            )
                                        </strong>
                                    </div>
                                    <div className="handover-kv">
                                        <span>Chờ kiểm định</span>
                                        <strong>{scannedBatch.pendingInspectionCount} túi</strong>
                                    </div>
                                </div>

                                <Table<ReturnBatchItemDto>
                                    size="small"
                                    rowKey="returnId"
                                    pagination={false}
                                    columns={scannedBatchColumns}
                                    dataSource={scannedBatch.items}
                                />

                                {scannedBatch.status === 'DISPATCHED' && (
                                    <Input
                                        maxLength={500}
                                        placeholder="Ghi chú lúc nhận thùng từ Lâm sàng (không bắt buộc)..."
                                        value={receiveNotes}
                                        onChange={(e) => setReceiveNotes(e.target.value)}
                                        disabled={receiveBatchMutation.isPending}
                                    />
                                )}

                                <div className="handover-footer-actions">
                                    <Button onClick={() => setScannedBatch(null)} disabled={receiveBatchMutation.isPending}>
                                        Đóng xem trước
                                    </Button>

                                    {scannedBatch.status === 'DISPATCHED' ? (
                                        <Button
                                            type="primary"
                                            size="large"
                                            icon={<CheckCircleOutlined />}
                                            loading={receiveBatchMutation.isPending}
                                            disabled={!canApprove}
                                            onClick={() => void handleConfirmReceiveBatch()}
                                        >
                                            Xác nhận nhận lô hoàn trả ({scannedBatch.totalItems} túi)
                                        </Button>
                                    ) : (
                                        <Button
                                            type="primary"
                                            size="large"
                                            icon={<RightOutlined />}
                                            onClick={() =>
                                                navigate(`/inventory/returns/${encodeURIComponent(scannedBatch.batchCode)}`, {
                                                    state: { batch: scannedBatch },
                                                })
                                            }
                                        >
                                            Kiểm định từng túi trong lô
                                        </Button>
                                    )}
                                </div>
                            </div>
                        )}
                    </div>
                </SectionCard>

                <SectionCard
                    title="Danh sách Lô & Túi chờ xử lý"
                    subtitle="Các lô hoàn trả từ Lâm sàng và túi máu đang chờ BBNK nhận/kiểm định."
                    extra={
                        <Button
                            size="small"
                            icon={<ReloadOutlined spin={isBatchesFetching || isPendingFetching} />}
                            onClick={() => {
                                void refetchBatches()
                                void refetchPending()
                            }}
                            disabled={isBatchesLoading || isPendingLoading}
                        >
                            Làm mới
                        </Button>
                    }
                >
                    <Tabs
                        size="small"
                        items={[
                            {
                                key: 'batches',
                                label: (
                                    <span>
                                        <InboxOutlined /> Lô hoàn trả ({batchItems.length})
                                    </span>
                                ),
                                children:
                                    batchItems.length > 0 ? (
                                        <div className="return-pending-list">
                                            {batchItems.map((batch) => {
                                                const badge = getBatchStatusBadge(batch.status)
                                                return (
                                                    <div key={batch.batchId} className="return-pending-item">
                                                        <div className="return-pending-item__top">
                                                            <span className="return-pending-item__code">{batch.batchCode}</span>
                                                            <StatusPill tone={badge.tone}>{badge.label}</StatusPill>
                                                        </div>
                                                        <div className="return-pending-item__title">
                                                            {batch.departmentName} - {batch.totalItems} túi máu
                                                            {batch.totalVolumeMl ? ` (${formatMl(batch.totalVolumeMl)})` : ''}
                                                        </div>
                                                        <div className="return-pending-item__meta">
                                                            Chờ kiểm định: <strong>{batch.pendingInspectionCount}</strong> - Tái nhập:{' '}
                                                            <strong>{batch.restockedCount}</strong> - Hủy: <strong>{batch.discardedCount}</strong>
                                                        </div>
                                                        <div className="return-pending-item__footer">
                                                            <div className="return-pending-item__time">
                                                                Xuất lúc {formatDateTime(batch.dispatchedAt || batch.createdAt)} -{' '}
                                                                {batch.dispatchedByName || 'Lâm sàng'}
                                                            </div>
                                                            {canApprove && (
                                                                <Button
                                                                    size="small"
                                                                    type="primary"
                                                                    ghost={batch.status !== 'DISPATCHED'}
                                                                    icon={<ScanOutlined />}
                                                                    onClick={() => {
                                                                        if (batch.status === 'DISPATCHED') {
                                                                            setScannedBatch(batch)
                                                                            window.scrollTo({ top: 0, behavior: 'smooth' })
                                                                        } else {
                                                                            navigate(`/inventory/returns/${encodeURIComponent(batch.batchCode)}`, {
                                                                                state: { batch },
                                                                            })
                                                                        }
                                                                    }}
                                                                >
                                                                    {batch.status === 'DISPATCHED' ? 'Nhận lô' : 'Kiểm định lô'}
                                                                </Button>
                                                            )}
                                                        </div>
                                                    </div>
                                                )
                                            })}
                                        </div>
                                    ) : (
                                        <Empty
                                            image={Empty.PRESENTED_IMAGE_SIMPLE}
                                            description="Chưa có lô hoàn trả nào."
                                        />
                                    ),
                            },
                            {
                                key: 'items',
                                label: `Túi chờ kiểm định (${pendingItems.length})`,
                                children:
                                    pendingItems.length > 0 ? (
                                        <div className="return-pending-list">
                                            {pendingItems.map((item) => {
                                                const hasClinicalWarning = (item.clinicalChecklistWarnings?.length ?? 0) > 0
                                                const mustDiscard = item.isExpired || item.requiresMandatoryDiscard

                                                return (
                                                    <div
                                                        key={item.returnId}
                                                        className={`return-pending-item${mustDiscard ? ' is-discard' : ''}`}
                                                    >
                                                        <div className="return-pending-item__top">
                                                            <span className="return-pending-item__code">{item.barcode}</span>
                                                            <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
                                                                {item.batchCode && <Tag color="blue">{item.batchCode}</Tag>}
                                                                {item.isExpired ? (
                                                                    <StatusPill tone="danger">Đã hết hạn</StatusPill>
                                                                ) : item.requiresMandatoryDiscard ? (
                                                                    <StatusPill tone="danger">Bắt buộc tiêu hủy</StatusPill>
                                                                ) : hasClinicalWarning ? (
                                                                    <StatusPill tone="warning">Có lưu ý bảo quản</StatusPill>
                                                                ) : (
                                                                    <StatusPill tone="primary">Chờ kiểm định</StatusPill>
                                                                )}
                                                            </div>
                                                        </div>
                                                        <div className="return-pending-item__title">
                                                            <BloodGroupTag value={item.bloodType} size="sm" />
                                                            <span>
                                                                {item.componentName} ({item.volumeMl} ml)
                                                            </span>
                                                        </div>
                                                        <div className="return-pending-item__meta">
                                                            {item.departmentName || 'Khoa lâm sàng'} - Mã phiếu: {item.returnCode}
                                                        </div>
                                                        <div className="return-pending-item__sub" title={item.returnReason}>
                                                            Lý do: {item.returnReason}
                                                        </div>
                                                        <div className="return-pending-item__footer">
                                                            <div className="return-pending-item__time">
                                                                Lập lúc {formatDateTime(item.processedAt)}
                                                            </div>
                                                            {canApprove && (
                                                                <Button
                                                                    size="small"
                                                                    type={item.requiresMandatoryDiscard ? 'default' : 'primary'}
                                                                    danger={item.requiresMandatoryDiscard}
                                                                    ghost={!item.requiresMandatoryDiscard}
                                                                    icon={<ScanOutlined />}
                                                                    loading={scanning}
                                                                    onClick={() => void handleScan(item.batchCode || item.barcode)}
                                                                >
                                                                    {item.batchCode
                                                                        ? 'Mở lô'
                                                                        : item.requiresMandatoryDiscard
                                                                          ? 'Mở & chuyển hủy'
                                                                          : 'Kiểm định'}
                                                                </Button>
                                                            )}
                                                        </div>
                                                    </div>
                                                )
                                            })}
                                        </div>
                                    ) : (
                                        <Empty
                                            image={Empty.PRESENTED_IMAGE_SIMPLE}
                                            description="Hiện chưa có túi hoàn trả nào đang chờ kiểm định."
                                        />
                                    ),
                            },
                        ]}
                    />
                </SectionCard>
            </div>
        </PageContainer>
    )
}
