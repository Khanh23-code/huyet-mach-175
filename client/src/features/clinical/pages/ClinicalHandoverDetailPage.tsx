import { useCallback, useEffect, useState } from 'react'
import { Alert, App, Button, Checkbox, Input, InputNumber, Result, Spin, Tooltip } from 'antd'
import {
    ArrowLeftOutlined,
    CheckCircleOutlined,
    ClockCircleOutlined,
    CopyOutlined,
    MedicineBoxOutlined,
} from '@ant-design/icons'
import { useLocation, useNavigate, useParams } from 'react-router-dom'
import { useCurrentUser } from '@/features/auth/useCurrentUser'
import { usePermission } from '@/features/auth/usePermission'
import { PERMISSIONS } from '@/config/permissions'
import { parseApiError } from '@/services/apiError'
import { computeRemainingSeconds, formatCountdown, formatDateTime } from '@/shared/formatters/date'
import { playScanBeep } from '@/shared/utils/scanSound'
import {
    BarcodeSvg,
    BloodGroupTag,
    PageContainer,
    PageHeader,
    StatusPill,
    UrgencyTag,
} from '@/shared/components'
import {
    useConfirmReceiveHandoverBatch,
    useHandoverBatchByCode,
    useHandoverSessionDetail,
} from '../hooks'
import { getStatusMeta, getStatusTone } from '../format'
import type { HandoverSessionDto } from '../types'
import '@/shared/styles/HandoverLayout.css'
import './ClinicalHandoverPages.css'

interface LocationState {
    session?: HandoverSessionDto
}

export default function ClinicalHandoverDetailPage() {
    const { message } = App.useApp()
    const navigate = useNavigate()
    const { sessionId: rawParam } = useParams<{ sessionId: string }>()
    const location = useLocation()
    const state = (location.state as LocationState | null) ?? null

    const { displayName, roleLabel } = useCurrentUser()
    const { can } = usePermission()
    const canEdit = can(PERMISSIONS.BLOOD_HANDOVER_EDIT)
    const confirmReceiveMutation = useConfirmReceiveHandoverBatch()

    const validParam = rawParam ? decodeURIComponent(rawParam).trim() : null
    const isBatchCodeParam = Boolean(validParam && /^LOT-HO-/i.test(validParam))

    const batchQuery = useHandoverBatchByCode(isBatchCodeParam ? validParam : null, {
        enabled: isBatchCodeParam,
        refetchInterval: (data) => (!data || data.status === 'DISPATCHED' || data.status === 'PREPARING' ? 5000 : false),
    })

    const sessionQuery = useHandoverSessionDetail(!isBatchCodeParam ? validParam : null, {
        enabled: !isBatchCodeParam && Boolean(validParam),
        refetchInterval: (data) => (!data || data.status === 'DISPATCHED' || data.status === 'PREPARING' ? 5000 : false),
    })

    const queriedSession = isBatchCodeParam ? batchQuery.data : sessionQuery.data
    const stateSession =
        state?.session &&
        (state.session.handoverSessionId === validParam ||
            state.session.batchCode?.toLowerCase() === validParam?.toLowerCase())
            ? state.session
            : null

    const [verifiedPhysicalMatch, setVerifiedPhysicalMatch] = useState<boolean>(false)
    const [expectedPatientCode, setExpectedPatientCode] = useState<string>('')
    const [confirmedBagCount, setConfirmedBagCount] = useState<number | null>(null)
    const [confirmError, setConfirmError] = useState<string | null>(null)
    const [confirmedResult, setConfirmedResult] = useState<HandoverSessionDto | null>(null)
    const [nowMs, setNowMs] = useState(() => Date.now())

    const activeSession = confirmedResult ?? queriedSession ?? stateSession

    useEffect(() => {
        if (activeSession?.status !== 'DISPATCHED') return
        const timer = window.setInterval(() => {
            setNowMs(Date.now())
        }, 1000)
        return () => window.clearInterval(timer)
    }, [activeSession?.status])

    const handleCopyBarcode = useCallback(
        async (barcode: string) => {
            try {
                await navigator.clipboard.writeText(barcode)
                message.success(`Đã sao chép mã ${barcode}`)
            } catch {
                message.info(`Mã túi máu: ${barcode}`)
            }
        },
        [message],
    )

    const remainingSeconds =
        activeSession && activeSession.status === 'DISPATCHED'
            ? computeRemainingSeconds(activeSession.expiresAt, nowMs)
            : 0
    const isDispatched = Boolean(activeSession?.status === 'DISPATCHED')
    const requiresPatientVerify = Boolean(activeSession && !activeSession.isOwnRequest)
    const canConfirm = Boolean(
        activeSession &&
            isDispatched &&
            !confirmedResult &&
            canEdit &&
            verifiedPhysicalMatch &&
            confirmedBagCount !== null &&
            confirmedBagCount > 0 &&
            (!requiresPatientVerify || expectedPatientCode.trim().length > 0) &&
            !confirmReceiveMutation.isPending,
    )

    const handleConfirmBatch = async () => {
        if (!activeSession || !canConfirm || confirmedBagCount === null) return
        setConfirmError(null)
        const batchCode = activeSession.batchCode || activeSession.sessionCode

        try {
            const res = await confirmReceiveMutation.mutateAsync({
                batchCode,
                data: {
                    confirmedBagCount,
                    expectedPatientCode: requiresPatientVerify ? expectedPatientCode.trim() : undefined,
                },
            })
            playScanBeep('success')
            setConfirmedResult(res)
        } catch (err) {
            playScanBeep('error')
            setConfirmError(parseApiError(err).message)
        }
    }

    const activeQuery = isBatchCodeParam ? batchQuery : sessionQuery
    const loadErrorMessage = !validParam
        ? 'Mã lô bàn giao không hợp lệ.'
        : activeQuery.isError
          ? parseApiError(activeQuery.error).message
          : null

    return (
        <PageContainer className="handover-page">
            <PageHeader
                breadcrumb={[
                    { title: 'Yêu cầu máu Lâm sàng', path: '/clinical/requests' },
                    { title: 'Nhận bàn giao túi máu', path: '/clinical/handovers' },
                    { title: activeSession?.batchCode || validParam || 'Chi tiết lô nhận' },
                ]}
                title="Kiểm đếm & Xác nhận Nhận Lô máu"
                subtitle="Kiểm đếm số lượng túi máu thực tế khớp với danh sách lô đã quét từ Ngân hàng máu và xác nhận nhận đủ cả lô."
                extra={
                    activeSession ? (
                        <StatusPill
                            tone={
                                activeSession.status === 'RECEIVED'
                                    ? 'success'
                                    : activeSession.status === 'DISPATCHED'
                                      ? remainingSeconds > 0 && remainingSeconds <= 60
                                          ? 'danger'
                                          : 'info'
                                      : activeSession.status === 'PREPARING'
                                        ? 'warning'
                                        : 'danger'
                            }
                        >
                            {activeSession.status === 'RECEIVED'
                                ? 'Đã xác nhận nhận đủ lô'
                                : activeSession.status === 'DISPATCHED'
                                  ? remainingSeconds > 0
                                      ? `Chờ nhận (${formatCountdown(remainingSeconds)})`
                                      : 'Đã chốt xuất — Chờ nhận'
                                  : activeSession.status === 'PREPARING'
                                    ? 'BBNK đang đóng gói'
                                    : activeSession.status === 'CANCELLED'
                                      ? 'Đã bị BBNK hủy'
                                      : 'Đã hết hạn'}
                        </StatusPill>
                    ) : (
                        <StatusPill tone="info">Đang tải lô</StatusPill>
                    )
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
                    <span className="handover-role-badge is-clin">CLIN</span>
                </div>

                {activeQuery.isLoading && !activeSession ? (
                    <div style={{ padding: 48, textAlign: 'center' }}>
                        <Spin tip="Đang tải thông tin lô bàn giao..." />
                    </div>
                ) : loadErrorMessage || !activeSession ? (
                    <Result
                        status="warning"
                        title="Không thể tải thông tin lô bàn giao"
                        subTitle={loadErrorMessage || 'Vui lòng quay lại quét lại mã barcode lô.'}
                        extra={
                            <Button type="primary" icon={<ArrowLeftOutlined />} onClick={() => navigate('/clinical/handovers')}>
                                Quay lại màn hình quét lô
                            </Button>
                        }
                    />
                ) : (
                    <>
                        <div className="clin-pending-item" style={{ display: 'flex', justifyContent: 'space-between', flexWrap: 'wrap', gap: 16 }}>
                            <div>
                                <div className="clin-pending-item__eyebrow">
                                    Lô {activeSession.batchCode || activeSession.sessionCode} -{' '}
                                    {activeSession.isOwnRequest ? 'Phiếu của bạn' : 'Nhận hộ trong khoa'}
                                </div>
                                <div className="clin-pending-item__title">
                                    {activeSession.requestCode} - {activeSession.patientName} ({activeSession.patientCode})
                                </div>
                                <div className="clin-pending-item__sub">
                                    {activeSession.departmentName || 'Khoa điều trị'} - BS {activeSession.doctorName || '—'} · Xuất kho lúc{' '}
                                    <strong>{formatDateTime(activeSession.dispatchedAt || activeSession.createdAt)}</strong> bởi{' '}
                                    {activeSession.dispatchedByName || activeSession.initiatedByName || 'KTV BBNK'}
                                </div>
                            </div>
                            <div className="clin-pending-item__right" style={{ alignItems: 'center', gap: 12 }}>
                                <div style={{ width: 170 }}>
                                    <BarcodeSvg value={activeSession.batchCode || activeSession.sessionCode} height={44} />
                                </div>
                                <UrgencyTag level={activeSession.urgencyLevel} />
                                <BloodGroupTag value={activeSession.patientBloodType} size="lg" />
                            </div>
                        </div>

                        {activeSession.status === 'PREPARING' && (
                            <Alert
                                type="warning"
                                showIcon
                                icon={<ClockCircleOutlined />}
                                message="BBNK đang đóng gói lô này"
                                description={`KTV kho máu đã quét ${activeSession.scannedItemsCount}/${activeSession.totalItemsCount} túi và chưa chốt xuất kho. Vui lòng đợi BBNK bấm chốt xuất trước khi xác nhận nhận.`}
                            />
                        )}

                        {activeSession.status === 'EXPIRED' && (
                            <Alert
                                type="error"
                                showIcon
                                message="Lô bàn giao đã hết hạn"
                                description="Toàn bộ túi máu trong lô đã quay về trạng thái giữ chỗ tại tủ kho. Vui lòng liên hệ Ngân hàng máu."
                            />
                        )}

                        {activeSession.status === 'CANCELLED' && (
                            <Alert
                                type="warning"
                                showIcon
                                message="Lô bàn giao đã bị Ngân hàng máu hủy"
                                description={
                                    activeSession.cancelReason ||
                                    'Toàn bộ túi máu giữ nguyên trạng thái giữ chỗ. Vui lòng liên hệ quầy Ngân hàng máu.'
                                }
                            />
                        )}

                        <div className="clin-reconcile-box">
                            <div className="clin-reconcile-head">
                                <div className="clin-reconcile-icon">
                                    <CheckCircleOutlined />
                                </div>
                                <div>
                                    <div className="clin-reconcile-title">
                                        Danh sách toàn bộ túi máu trong lô ({activeSession.items.length} túi)
                                    </div>
                                    <div className="clin-reconcile-sub">
                                        Kiểm đếm mắt thường số lượng túi máu vật lý trong thùng khớp hoàn toàn với bảng bên dưới (không cần bắn lại từng túi).
                                    </div>
                                </div>
                            </div>

                            <table className="clin-reconcile-table">
                                <thead>
                                    <tr>
                                        <th>#</th>
                                        <th>Mã túi máu</th>
                                        <th>Nhóm máu</th>
                                        <th>Chế phẩm &amp; thể tích</th>
                                        <th>Hạn sử dụng</th>
                                        <th>Trạng thái</th>
                                    </tr>
                                </thead>
                                <tbody>
                                    {activeSession.items.map((item, idx) => (
                                        <tr key={item.allocationId}>
                                            <td>{idx + 1}</td>
                                            <td>
                                                <div className="handover-code-cell">
                                                    <strong className="text-mono">{item.barcode}</strong>
                                                    <Tooltip title="Sao chép mã">
                                                        <Button
                                                            type="text"
                                                            size="small"
                                                            icon={<CopyOutlined />}
                                                            onClick={() => void handleCopyBarcode(item.barcode)}
                                                        />
                                                    </Tooltip>
                                                </div>
                                            </td>
                                            <td>
                                                <BloodGroupTag value={item.bloodType} size="sm" />
                                            </td>
                                            <td>
                                                <strong>{item.componentName}</strong> ({item.componentCode} - {item.volumeMl} ml)
                                            </td>
                                            <td>{formatDateTime(item.expiredAt)}</td>
                                            <td>
                                                {activeSession.status === 'RECEIVED' ? (
                                                    <StatusPill tone="success">Đã nhận về khoa</StatusPill>
                                                ) : (
                                                    <StatusPill tone="info" dot={false}>
                                                        {item.isScannedAtDispatch ? 'Đã kiểm xuất BBNK' : 'Trong lô'}
                                                    </StatusPill>
                                                )}
                                            </td>
                                        </tr>
                                    ))}
                                </tbody>
                            </table>
                        </div>

                        {isDispatched && !confirmedResult && (
                            <div className="handover-detail-box">
                                {requiresPatientVerify && (
                                    <>
                                        <Alert
                                            type="warning"
                                            showIcon
                                            message="Xác nhận nhận hộ trong khoa"
                                            description="Bạn đang nhận lô máu cho phiếu của bác sĩ khác trong khoa. Vui lòng nhập chính xác Mã người bệnh để đối soát."
                                        />
                                        <div>
                                            <label
                                                htmlFor="expected-patient-code"
                                                style={{ display: 'block', fontWeight: 600, fontSize: 'var(--text-sm)', marginBottom: 6 }}
                                            >
                                                Mã người bệnh đối soát <span style={{ color: 'var(--c-danger)' }}>*</span>
                                            </label>
                                            <Input
                                                id="expected-patient-code"
                                                size="large"
                                                placeholder="Nhập hoặc quét mã người bệnh đối soát..."
                                                value={expectedPatientCode}
                                                onChange={(e) => {
                                                    setExpectedPatientCode(e.target.value)
                                                    if (confirmError) setConfirmError(null)
                                                }}
                                                disabled={confirmReceiveMutation.isPending}
                                            />
                                        </div>
                                    </>
                                )}

                                <div>
                                    <label
                                        htmlFor="confirmed-bag-count"
                                        style={{ display: 'block', fontWeight: 600, fontSize: 'var(--text-sm)', marginBottom: 6 }}
                                    >
                                        Số lượng túi máu vật lý kiểm đếm được <span style={{ color: 'var(--c-danger)' }}>*</span>
                                    </label>
                                    <InputNumber
                                        id="confirmed-bag-count"
                                        size="large"
                                        min={1}
                                        precision={0}
                                        style={{ width: '100%' }}
                                        placeholder="Nhập số lượng túi bạn đếm được tại quầy..."
                                        value={confirmedBagCount}
                                        onChange={(val) => {
                                            setConfirmedBagCount(typeof val === 'number' ? val : null)
                                            if (confirmError) setConfirmError(null)
                                        }}
                                        disabled={confirmReceiveMutation.isPending}
                                    />
                                </div>

                                <Checkbox
                                    checked={verifiedPhysicalMatch}
                                    onChange={(e) => setVerifiedPhysicalMatch(e.target.checked)}
                                    disabled={confirmReceiveMutation.isPending}
                                >
                                    Tôi đã kiểm đếm đủ <strong>{activeSession.items.length} túi máu</strong> vật lý và đối chiếu đúng thông tin lô{' '}
                                    <strong>{activeSession.batchCode || activeSession.sessionCode}</strong>.
                                </Checkbox>
                            </div>
                        )}

                        {confirmError && (
                            <Alert
                                type="error"
                                showIcon
                                closable
                                onClose={() => setConfirmError(null)}
                                message="Xác nhận tiếp nhận thất bại"
                                description={confirmError}
                            />
                        )}

                        {activeSession.status === 'RECEIVED' && (
                            <Alert
                                type="success"
                                showIcon
                                message={`Tiếp nhận thành công lô ${activeSession.batchCode || activeSession.sessionCode} (${activeSession.items.length} túi máu)`}
                                description={
                                    <div style={{ display: 'grid', gap: 4, marginTop: 4 }}>
                                        <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
                                            <span>
                                                Toàn bộ túi đã chuyển trạng thái <strong>Đã xuất kho</strong> - Trạng thái phiếu{' '}
                                                <strong>{activeSession.requestCode}</strong>:
                                            </span>
                                            <StatusPill tone={getStatusTone(activeSession.requestStatus)} dot={false}>
                                                {getStatusMeta(activeSession.requestStatus).label}
                                            </StatusPill>
                                        </div>
                                        <div>
                                            Người tiếp nhận: <strong>{activeSession.confirmedByName || displayName}</strong> - Thời gian:{' '}
                                            {formatDateTime(activeSession.confirmedAt)}
                                        </div>
                                    </div>
                                }
                            />
                        )}

                        <div className="handover-footer-actions">
                            <Button
                                icon={<ArrowLeftOutlined />}
                                onClick={() => navigate('/clinical/handovers')}
                                disabled={confirmReceiveMutation.isPending}
                            >
                                {activeSession.status === 'RECEIVED' ? 'Quay lại nhận lô tiếp theo' : 'Quay lại danh sách lô'}
                            </Button>

                            {isDispatched && !confirmedResult && (
                                <Button
                                    type="primary"
                                    size="large"
                                    icon={<CheckCircleOutlined />}
                                    loading={confirmReceiveMutation.isPending}
                                    disabled={!canConfirm}
                                    onClick={() => void handleConfirmBatch()}
                                >
                                    Xác nhận đã nhận đủ lô ({activeSession.items.length} túi)
                                </Button>
                            )}
                        </div>
                    </>
                )}
            </section>
        </PageContainer>
    )
}
