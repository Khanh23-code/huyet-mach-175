import { useCallback, useEffect, useMemo, useState } from 'react'
import { Alert, App, Button, Empty, Input, InputNumber, Spin, Table, Tabs } from 'antd'
import type { ColumnsType } from 'antd/es/table'
import {
    CheckCircleOutlined,
    ClockCircleOutlined,
    HeartOutlined,
    MedicineBoxOutlined,
    ReloadOutlined,
    ScanOutlined,
} from '@ant-design/icons'
import { useNavigate, useSearchParams } from 'react-router-dom'
import { useCurrentUser } from '@/features/auth/useCurrentUser'
import { usePermission } from '@/features/auth/usePermission'
import { PERMISSIONS } from '@/config/permissions'
import { parseApiError } from '@/services/apiError'
import { computeRemainingSeconds, formatCountdown, formatDateTime } from '@/shared/formatters/date'
import { playScanBeep } from '@/shared/utils/scanSound'
import {
    BarcodeScanBox,
    BarcodeSvg,
    BloodGroupTag,
    PageContainer,
    PageHeader,
    StatusPill,
    UrgencyTag,
} from '@/shared/components'
import { clinicalApi } from '../clinicalApi'
import { ConfirmTransfusionModal } from '../components/ConfirmTransfusionModal'
import { useConfirmReceiveHandoverBatch, usePendingHandoverSessions } from '../hooks'
import type {
    ConfirmTransfusionResponse,
    HandoverSessionDto,
    HandoverSessionItemDto,
    TransfusionScanDto,
} from '../types'
import '@/shared/styles/HandoverLayout.css'
import './ClinicalHandoverPages.css'

type HandoverPageTab = 'receive' | 'transfuse'

export default function ClinicalHandoverScanPage() {
    const { message } = App.useApp()
    const navigate = useNavigate()
    const [searchParams, setSearchParams] = useSearchParams()
    const { displayName, roleLabel } = useCurrentUser()
    const { can } = usePermission()
    const canView = can(PERMISSIONS.BLOOD_REQUEST_VIEW)
    const canEdit = can(PERMISSIONS.BLOOD_HANDOVER_EDIT)
    const canTransfuse = can(PERMISSIONS.TRANSFUSION_EDIT)

    const requestedTab: HandoverPageTab = searchParams.get('tab') === 'transfuse' ? 'transfuse' : 'receive'
    const initialTab: HandoverPageTab =
        requestedTab === 'transfuse'
            ? canTransfuse
                ? 'transfuse'
                : 'receive'
            : canEdit
              ? 'receive'
              : 'transfuse'
    const [activeTab, setActiveTab] = useState<HandoverPageTab>(initialTab)

    const {
        data: pendingSessions = [],
        isLoading: isPendingLoading,
        isFetching: isPendingFetching,
        refetch: refetchPending,
    } = usePendingHandoverSessions(undefined, { enabled: canView && canEdit, refetchInterval: 5000 })

    const confirmReceiveMutation = useConfirmReceiveHandoverBatch()

    const [verifying, setVerifying] = useState(false)
    const [errorMsg, setErrorMsg] = useState<string | null>(null)
    const [scannedBatch, setScannedBatch] = useState<HandoverSessionDto | null>(null)
    const [expectedPatientCode, setExpectedPatientCode] = useState('')
    const [confirmedBagCount, setConfirmedBagCount] = useState<number | null>(null)
    const [confirmError, setConfirmError] = useState<string | null>(null)
    const [nowMs, setNowMs] = useState(() => Date.now())

    // State cho sub-tab Truyền máu tại giường (ISSUED -> TRANSFUSED)
    const [scanningTransfusion, setScanningTransfusion] = useState(false)
    const [transfusionErrorMsg, setTransfusionErrorMsg] = useState<string | null>(null)
    const [scannedTransfusionBag, setScannedTransfusionBag] = useState<TransfusionScanDto | null>(null)
    const [transfusionModalOpen, setTransfusionModalOpen] = useState(false)
    const [lastTransfusion, setLastTransfusion] = useState<ConfirmTransfusionResponse | null>(null)

    const dispatchedSessions = useMemo(
        () => pendingSessions.filter((s) => s.status === 'DISPATCHED'),
        [pendingSessions],
    )

    useEffect(() => {
        if (pendingSessions.length === 0) return
        const timer = window.setInterval(() => {
            setNowMs(Date.now())
        }, 1000)
        return () => window.clearInterval(timer)
    }, [pendingSessions.length])

    const handleTabChange = (key: string) => {
        const nextTab: HandoverPageTab = key === 'transfuse' ? 'transfuse' : 'receive'
        setActiveTab(nextTab)
        if (nextTab === 'transfuse') {
            setSearchParams({ tab: 'transfuse' }, { replace: true })
        } else {
            setSearchParams({}, { replace: true })
        }
    }

    const handleScanBatch = useCallback(
        async (rawCode: string) => {
            const code = rawCode.trim()
            if (!code) return

            if (!canView) {
                const msg = 'Bạn chưa có quyền tra cứu hoặc xác nhận nhận lô máu.'
                setErrorMsg(msg)
                message.error(msg)
                return
            }

            setVerifying(true)
            setErrorMsg(null)
            setConfirmError(null)
            setExpectedPatientCode('')

            try {
                // Hỗ trợ quét trực tiếp batchCode (LOT-HO-...) 1 lần duy nhất
                const batch = await clinicalApi.getHandoverBatchByCode(code)
                playScanBeep('success')
                setScannedBatch(batch)
                message.success(`Đã tải thông tin lô ${batch.batchCode || batch.sessionCode} (${batch.items.length} túi máu).`)
            } catch (batchErr) {
                // Fallback nhẹ nếu người dùng lỡ quét barcode 1 túi thay vì barcode lô
                try {
                    const latestSessions = await clinicalApi.getPendingHandoverSessions()
                    const normalized = code.toLowerCase()
                    const matchedSession = latestSessions.find(
                        (s) =>
                            s.batchCode?.toLowerCase() === normalized ||
                            s.sessionCode?.toLowerCase() === normalized ||
                            s.items.some((item) => item.barcode.trim().toLowerCase() === normalized),
                    )
                    if (matchedSession) {
                        playScanBeep('success')
                        setScannedBatch(matchedSession)
                        message.success(
                            `Đã tìm thấy lô ${matchedSession.batchCode || matchedSession.sessionCode} (${matchedSession.items.length} túi).`,
                        )
                        return
                    }
                } catch {
                    // ignore fallback fetch error
                }

                playScanBeep('error')
                const msg = parseApiError(batchErr).message
                setErrorMsg(msg)
                message.error(msg)
            } finally {
                setVerifying(false)
            }
        },
        [canView, message],
    )

    const handleConfirmReceiveBatch = async () => {
        if (!scannedBatch || !canEdit || confirmReceiveMutation.isPending || confirmedBagCount === null) return
        const code = scannedBatch.batchCode || scannedBatch.sessionCode
        setConfirmError(null)
        try {
            const received = await confirmReceiveMutation.mutateAsync({
                batchCode: code,
                data: {
                    confirmedBagCount,
                    expectedPatientCode: !scannedBatch.isOwnRequest ? expectedPatientCode.trim() : undefined,
                },
            })
            playScanBeep('success')
            setScannedBatch(received)
            setExpectedPatientCode('')
            setConfirmedBagCount(null)
        } catch (err) {
            playScanBeep('error')
            setConfirmError(parseApiError(err).message)
        }
    }

    const handleTransfusionScan = useCallback(
        async (rawBarcode: string) => {
            const barcode = rawBarcode.trim()
            if (!barcode) return

            if (!canView) {
                const msg = 'Bạn chưa có quyền kiểm tra túi máu truyền tại giường.'
                setTransfusionErrorMsg(msg)
                message.error(msg)
                return
            }

            setScanningTransfusion(true)
            setTransfusionErrorMsg(null)

            try {
                const data = await clinicalApi.scanTransfusionBag(barcode)
                if (data.bagStatus !== 'ISSUED') {
                    const msg = `Túi máu "${data.barcode}" hiện không ở trạng thái đã xuất kho, không thể thực hiện truyền máu tại giường.`
                    setTransfusionErrorMsg(msg)
                    message.error(msg)
                    return
                }

                setScannedTransfusionBag(data)
                setTransfusionModalOpen(true)
            } catch (err) {
                const msg = parseApiError(err).message
                setTransfusionErrorMsg(msg)
                message.error(msg)
            } finally {
                setScanningTransfusion(false)
            }
        },
        [canView, message],
    )

    const batchItemColumns: ColumnsType<HandoverSessionItemDto> = useMemo(
        () => [
            {
                title: '#',
                key: 'idx',
                width: 50,
                render: (_, __, idx) => idx + 1,
            },
            {
                title: 'MÃ TÚI MÁU',
                dataIndex: 'barcode',
                key: 'barcode',
                render: (val: string) => <span className="handover-code-mono">{val}</span>,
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
                        <strong>{item.componentName}</strong> ({item.componentCode} · {item.volumeMl} ml)
                    </div>
                ),
            },
            {
                title: 'HẠN SỬ DỤNG',
                dataIndex: 'expiredAt',
                key: 'expiredAt',
                render: (val: string) => formatDateTime(val),
            },
        ],
        [],
    )

    const requiresPatientVerify = Boolean(scannedBatch && !scannedBatch.isOwnRequest)
    const canConfirmScannedBatch = Boolean(
        scannedBatch &&
            scannedBatch.status === 'DISPATCHED' &&
            canEdit &&
            confirmedBagCount !== null &&
            confirmedBagCount > 0 &&
            (!requiresPatientVerify || expectedPatientCode.trim().length > 0) &&
            !confirmReceiveMutation.isPending,
    )

    return (
        <PageContainer className="handover-page">
            <PageHeader
                breadcrumb={[
                    { title: 'Yêu cầu máu Lâm sàng', path: '/clinical/requests' },
                    { title: 'Nhận & truyền túi máu' },
                ]}
                title="Nhận Lô máu & Truyền tại giường"
                subtitle="Quét 1 lần mã barcode lô trên thùng lạnh để kiểm đếm và tiếp nhận toàn bộ túi máu, hoặc quét túi đã xuất kho để truyền tại giường."
                extra={
                    <StatusPill tone={dispatchedSessions.length > 0 ? 'warning' : 'neutral'} pulse={dispatchedSessions.length > 0}>
                        {dispatchedSessions.length > 0
                            ? `${dispatchedSessions.length} lô chờ nhận`
                            : 'Chưa có lô chờ nhận'}
                    </StatusPill>
                }
            />

            <section className="handover-card">
                <div className="handover-role-bar">
                    <div className="handover-role-info">
                        <div className="handover-role-icon is-clin">
                            <MedicineBoxOutlined />
                        </div>
                        <div>
                            <div className="handover-role-title">Nhân viên / Điều dưỡng lâm sàng</div>
                            <div className="handover-role-sub">
                                {displayName} - {roleLabel || 'Khoa Lâm sàng'}
                            </div>
                        </div>
                    </div>
                    <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
                        {activeTab === 'receive' && (
                            <Button
                                size="small"
                                icon={<ReloadOutlined spin={isPendingFetching} />}
                                onClick={() => {
                                    setNowMs(Date.now())
                                    void refetchPending()
                                }}
                                disabled={isPendingLoading || isPendingFetching}
                            >
                                Làm mới danh sách lô
                            </Button>
                        )}
                        <span className="handover-role-badge is-clin">CLIN</span>
                    </div>
                </div>

                <Tabs
                    activeKey={activeTab}
                    onChange={handleTabChange}
                    items={[
                        ...(canEdit
                            ? [
                                  {
                                      key: 'receive',
                            label: (
                                <span>
                                    <ScanOutlined /> Quét mã Lô nhận máu
                                    {dispatchedSessions.length > 0 ? ` (${dispatchedSessions.length})` : ''}
                                </span>
                            ),
                            children: (
                                <div style={{ display: 'grid', gap: 18 }}>
                                    <Alert
                                        type="info"
                                        showIcon
                                        message="Nhận cả lô chỉ với 1 lần quét mã Lô (LOT-HO-...)"
                                        description="Điều dưỡng quét trực tiếp barcode mã lô dán trên thùng lạnh (không cần quét lại từng túi). Kiểm đếm số lượng túi vật lý khớp danh sách hiển thị và bấm 'Xác nhận đã nhận đủ lô'."
                                    />

                                    <BarcodeScanBox
                                        title="Quét mã barcode Lô máu để tiếp nhận"
                                        description="Đưa máy quét vào mã vạch lô trên phiếu giao nhận / thùng lạnh (LOT-HO-yyyyMMdd-XXXX)."
                                        placeholder="Quét hoặc nhập mã lô (LOT-HO-...)..."
                                        submitLabel="Tải thông tin lô"
                                        loading={verifying}
                                        errorMessage={errorMsg}
                                        onClearError={() => setErrorMsg(null)}
                                        onScan={handleScanBatch}
                                    />

                                    {scannedBatch && (
                                        <div className="handover-detail-box" style={{ borderColor: 'var(--c-info)', gap: 16 }}>
                                            <div className="handover-detail-box__header">
                                                <div>
                                                    <div className="handover-detail-box__eyebrow">
                                                        Thông tin lô bàn giao ({scannedBatch.isOwnRequest ? 'Phiếu của bạn' : 'Nhận hộ trong khoa'})
                                                    </div>
                                                    <div className="handover-detail-box__code">
                                                        {scannedBatch.batchCode || scannedBatch.sessionCode} · {scannedBatch.requestCode}
                                                    </div>
                                                </div>
                                                <div style={{ display: 'flex', alignItems: 'center', gap: 12 }}>
                                                    <div style={{ width: 190 }}>
                                                        <BarcodeSvg
                                                            value={scannedBatch.batchCode || scannedBatch.sessionCode}
                                                            height={46}
                                                        />
                                                    </div>
                                                    <StatusPill
                                                        tone={
                                                            scannedBatch.status === 'RECEIVED'
                                                                ? 'success'
                                                                : scannedBatch.status === 'DISPATCHED'
                                                                  ? 'info'
                                                                  : 'warning'
                                                        }
                                                    >
                                                        {scannedBatch.status === 'RECEIVED'
                                                            ? 'Đã nhận đủ lô'
                                                            : scannedBatch.status === 'DISPATCHED'
                                                              ? 'Chờ nhận tại lâm sàng'
                                                              : scannedBatch.status === 'PREPARING'
                                                                ? 'BBNK đang đóng gói'
                                                                : scannedBatch.status}
                                                    </StatusPill>
                                                </div>
                                            </div>

                                            <div className="handover-detail-grid">
                                                <div className="handover-kv">
                                                    <span>Mã lô</span>
                                                    <strong className="text-mono">{scannedBatch.batchCode || scannedBatch.sessionCode}</strong>
                                                </div>
                                                <div className="handover-kv">
                                                    <span>Thời gian xuất kho</span>
                                                    <strong>{formatDateTime(scannedBatch.dispatchedAt || scannedBatch.createdAt)}</strong>
                                                </div>
                                                <div className="handover-kv">
                                                    <span>Tổng số túi trong lô</span>
                                                    <strong>{scannedBatch.totalItemsCount || scannedBatch.items.length} túi máu</strong>
                                                </div>
                                                <div className="handover-kv">
                                                    <span>Người bệnh</span>
                                                    <strong>
                                                        {scannedBatch.patientName} ({scannedBatch.patientCode}) ·{' '}
                                                        <BloodGroupTag value={scannedBatch.patientBloodType} size="sm" />
                                                    </strong>
                                                </div>
                                            </div>

                                            <Table<HandoverSessionItemDto>
                                                size="small"
                                                rowKey="allocationId"
                                                columns={batchItemColumns}
                                                dataSource={scannedBatch.items}
                                                pagination={false}
                                            />

                                            {scannedBatch.status === 'DISPATCHED' && (
                                                <div style={{ display: 'grid', gap: 10 }}>
                                                    {requiresPatientVerify && (
                                                        <div style={{ display: 'grid', gap: 8 }}>
                                                            <Alert
                                                                type="warning"
                                                                showIcon
                                                                message="Nhận hộ trong khoa — Bắt buộc đối soát mã người bệnh"
                                                                description={`Bạn đang nhận lô máu cho phiếu của BS ${scannedBatch.doctorName || 'khác'}. Vui lòng nhập chính xác Mã người bệnh.`}
                                                            />
                                                            <Input
                                                                size="large"
                                                                placeholder="Nhập hoặc quét mã người bệnh đối soát..."
                                                                value={expectedPatientCode}
                                                                onChange={(e) => setExpectedPatientCode(e.target.value)}
                                                                disabled={confirmReceiveMutation.isPending}
                                                            />
                                                        </div>
                                                    )}
                                                    <div>
                                                        <label
                                                            style={{ display: 'block', fontWeight: 600, fontSize: 'var(--text-sm)', marginBottom: 6 }}
                                                        >
                                                            Số lượng túi máu vật lý kiểm đếm được <span style={{ color: 'var(--c-danger)' }}>*</span>
                                                        </label>
                                                        <InputNumber
                                                            size="large"
                                                            min={1}
                                                            precision={0}
                                                            style={{ width: '100%' }}
                                                            placeholder="Nhập số lượng túi bạn đếm được tại quầy..."
                                                            value={confirmedBagCount}
                                                            onChange={(val) => setConfirmedBagCount(typeof val === 'number' ? val : null)}
                                                            disabled={confirmReceiveMutation.isPending}
                                                        />
                                                    </div>
                                                </div>
                                            )}

                                            {confirmError && (
                                                <Alert
                                                    type="error"
                                                    showIcon
                                                    closable
                                                    onClose={() => setConfirmError(null)}
                                                    message="Xác nhận nhận lô thất bại"
                                                    description={confirmError}
                                                />
                                            )}

                                            {scannedBatch.status === 'RECEIVED' && (
                                                <Alert
                                                    type="success"
                                                    showIcon
                                                    message={`Đã tiếp nhận đủ lô ${scannedBatch.batchCode || scannedBatch.sessionCode} (${scannedBatch.items.length} túi)`}
                                                    description={`Toàn bộ túi đã chuyển sang trạng thái Đã xuất kho lâm sàng lúc ${formatDateTime(scannedBatch.confirmedAt)} bởi ${scannedBatch.confirmedByName || displayName}.`}
                                                />
                                            )}

                                            <div className="handover-footer-actions">
                                                <Button
                                                    onClick={() =>
                                                        navigate(
                                                            `/clinical/handovers/${encodeURIComponent(scannedBatch.batchCode || scannedBatch.handoverSessionId)}`,
                                                            { state: { session: scannedBatch } },
                                                        )
                                                    }
                                                >
                                                    Mở trang chi tiết lô
                                                </Button>

                                                {scannedBatch.status === 'DISPATCHED' && (
                                                    <Button
                                                        type="primary"
                                                        size="large"
                                                        icon={<CheckCircleOutlined />}
                                                        loading={confirmReceiveMutation.isPending}
                                                        disabled={!canConfirmScannedBatch}
                                                        onClick={() => void handleConfirmReceiveBatch()}
                                                    >
                                                        Xác nhận đã nhận đủ lô ({scannedBatch.items.length} túi)
                                                    </Button>
                                                )}
                                            </div>
                                        </div>
                                    )}

                                    {isPendingLoading ? (
                                        <div style={{ padding: 36, textAlign: 'center' }}>
                                            <Spin tip="Đang tải danh sách lô bàn giao chờ nhận tại khoa..." />
                                        </div>
                                    ) : dispatchedSessions.length > 0 ? (
                                        <div className="handover-session-list">
                                            {dispatchedSessions.map((session) => {
                                                const remaining = computeRemainingSeconds(session.expiresAt, nowMs)
                                                const isExpiring = remaining <= 60
                                                const batchCode = session.batchCode || session.sessionCode
                                                return (
                                                    <div key={session.handoverSessionId} className="clin-pending-item" style={{ display: 'grid', gap: 12 }}>
                                                        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: 16, flexWrap: 'wrap' }}>
                                                            <div>
                                                                <div className="clin-pending-item__eyebrow">
                                                                    Lô {batchCode} - {session.isOwnRequest ? 'Phiếu của bạn' : 'Nhận hộ trong khoa'}
                                                                </div>
                                                                <div className="clin-pending-item__title">
                                                                    {session.requestCode} - {session.patientName} ({session.patientCode})
                                                                </div>
                                                                <div className="clin-pending-item__sub">
                                                                    {session.departmentName || 'Khoa điều trị'} - BS {session.doctorName || '—'} - Xuất kho lúc{' '}
                                                                    {formatDateTime(session.dispatchedAt || session.createdAt)} bởi {session.dispatchedByName || session.initiatedByName || 'KTV BBNK'}
                                                                </div>
                                                            </div>

                                                            <div className="clin-pending-item__right" style={{ flexWrap: 'wrap' }}>
                                                                <UrgencyTag level={session.urgencyLevel} />
                                                                <BloodGroupTag value={session.patientBloodType} size="lg" />
                                                                <StatusPill tone={isExpiring ? 'danger' : 'info'} pulse={remaining > 0}>
                                                                    <ClockCircleOutlined />{' '}
                                                                    {remaining > 0 ? `Còn ${formatCountdown(remaining)}` : 'Chờ nhận'}
                                                                </StatusPill>
                                                                <Button
                                                                    type="primary"
                                                                    icon={<ScanOutlined />}
                                                                    onClick={() =>
                                                                        navigate(`/clinical/handovers/${encodeURIComponent(batchCode)}`, {
                                                                            state: { session },
                                                                        })
                                                                    }
                                                                >
                                                                    Kiểm đếm &amp; Nhận lô ({session.items.length} túi)
                                                                </Button>
                                                            </div>
                                                        </div>

                                                        <div className="handover-session-items">
                                                            {session.items.map((item) => (
                                                                <div key={item.allocationId} className="handover-session-chip">
                                                                    <span className="text-mono" style={{ fontWeight: 700, color: 'var(--c-text)' }}>
                                                                        {item.barcode}
                                                                    </span>
                                                                    <span>
                                                                        {item.componentCode} - {item.bloodType} - {item.volumeMl}ml
                                                                    </span>
                                                                </div>
                                                            ))}
                                                        </div>
                                                    </div>
                                                )
                                            })}
                                        </div>
                                    ) : (
                                        <Empty
                                            image={Empty.PRESENTED_IMAGE_SIMPLE}
                                            description="Hiện không có lô bàn giao nào đã chốt xuất chờ nhận tại khoa của bạn."
                                        />
                                    )}
                                </div>
                            ),
                                  },
                              ]
                            : []),
                        ...(canTransfuse
                            ? [
                                  {
                                      key: 'transfuse',
                            label: (
                                <span>
                                    <HeartOutlined /> Truyền máu tại giường
                                </span>
                            ),
                            children: (
                                <div style={{ display: 'grid', gap: 18 }}>
                                    <Alert
                                        type="info"
                                        showIcon
                                        message="Đối chiếu an toàn trước khi bắt đầu truyền máu tại giường"
                                        description="Chỉ các túi máu đang ở trạng thái Đã xuất kho thuộc khoa của bạn mới được phép truyền. Quét mã vạch túi máu để mở hộp thoại xác nhận mã người bệnh trước khi chuyển sang trạng thái Đã truyền."
                                    />

                                    {lastTransfusion && (
                                        <Alert
                                            type="success"
                                            showIcon
                                            closable
                                            onClose={() => setLastTransfusion(null)}
                                            icon={<CheckCircleOutlined />}
                                            message={`Đã xác nhận truyền túi máu ${lastTransfusion.barcode}`}
                                            description={
                                                <div style={{ display: 'grid', gap: 4, marginTop: 4 }}>
                                                    <div>
                                                        Người bệnh: <strong>{lastTransfusion.patientName}</strong> ({lastTransfusion.patientCode}) - Nhóm máu:{' '}
                                                        <strong>{lastTransfusion.patientBloodType}</strong>
                                                    </div>
                                                    <div>
                                                        Phiếu yêu cầu: <strong>{lastTransfusion.requestCode}</strong> - Chế phẩm:{' '}
                                                        {lastTransfusion.componentName} ({lastTransfusion.bloodType})
                                                    </div>
                                                    <div>
                                                        Thời gian xác nhận: {formatDateTime(lastTransfusion.transfusedAt)}
                                                        {lastTransfusion.confirmedByName ? ` - Thực hiện bởi: ${lastTransfusion.confirmedByName}` : ''}
                                                    </div>
                                                </div>
                                            }
                                        />
                                    )}

                                    <BarcodeScanBox
                                        title="Quét barcode túi máu để xác nhận truyền cho người bệnh"
                                        description="Hệ thống kiểm tra trạng thái túi máu ngay trên giao diện và hiển thị hộp thoại nhập mã vòng tay người bệnh."
                                        placeholder="Nhập hoặc quét mã barcode túi máu đã xuất kho..."
                                        submitLabel="Kiểm tra & mở xác nhận"
                                        loading={scanningTransfusion}
                                        errorMessage={transfusionErrorMsg}
                                        onClearError={() => setTransfusionErrorMsg(null)}
                                        onScan={handleTransfusionScan}
                                    />
                                </div>
                            ),
                                  },
                              ]
                            : []),
                    ]}
                />
            </section>

            <ConfirmTransfusionModal
                open={transfusionModalOpen}
                bag={scannedTransfusionBag}
                onClose={() => setTransfusionModalOpen(false)}
                onConfirmed={(res) => {
                    setLastTransfusion(res)
                    setTransfusionErrorMsg(null)
                }}
            />
        </PageContainer>
    )
}
