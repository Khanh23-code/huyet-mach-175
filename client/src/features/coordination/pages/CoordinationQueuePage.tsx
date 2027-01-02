import { useEffect, useMemo, useState } from 'react'
import { Alert, Button, Empty, Modal, Skeleton, Space, message } from 'antd'
import { ExclamationCircleOutlined, ReloadOutlined } from '@ant-design/icons'
import { PERMISSIONS } from '@/config/permissions'
import Can from '@/features/auth/components/Can'
import { usePermission } from '@/features/auth/usePermission'
import { getIssuanceModeMeta, getStatusMeta, getStatusTone } from '@/features/clinical/format'
import { PageContainer, PageHeader, StatusPill, UrgencyTag } from '@/shared/components'
import { formatBloodGroup } from '@/shared/formatters/medical'
import { evaluateAllocationVolume, formatMl } from '@/shared/utils/volumePolicy'
import {
    useAllocateBags,
    useAvailableBags,
    useCoordinationQueue,
    useRequestDetail,
} from '../hooks'
import type { AllocateBloodBagsResponse, BloodRequestItemDetailDto } from '../types'
import AllocateSuccessModal from '../components/AllocateSuccessModal'
import RejectRequestModal from '../components/RejectRequestModal'
import QueueSidebar from '../components/queue/QueueSidebar'
import RequestAllocationTab from '../components/queue/RequestAllocationTab'
import RequestReviewTab from '../components/queue/RequestReviewTab'
import './CoordinationQueuePage.css'

export default function CoordinationQueuePage() {
    const { can } = usePermission()
    const canApprove = can(PERMISSIONS.BLOOD_REQUEST_APPROVE)

    const {
        data: queueData,
        loading: queueLoading,
        isFetching: queueFetching,
        error: queueError,
        filter,
        setFilter,
        refetch: refetchQueue,
    } = useCoordinationQueue()

    const [selectedRequestId, setSelectedRequestId] = useState<string | null>(null)
    const {
        data: requestDetail,
        loading: detailLoading,
        isFetching: detailFetching,
        error: detailError,
        refetch: refetchDetail,
    } = useRequestDetail(selectedRequestId)

    const [activeTab, setActiveTab] = useState<'review' | 'allocation'>('review')
    const [reviewedRequestIds, setReviewedRequestIds] = useState<Record<string, boolean>>({})
    const [activeItemId, setActiveItemId] = useState<string | null>(null)
    const [includeCompatible, setIncludeCompatible] = useState<boolean>(false)
    const [allowEmergencyRhOverride, setAllowEmergencyRhOverride] = useState<boolean>(false)
    const [emergencyOverrideReason, setEmergencyOverrideReason] = useState<string>('')
    const [varianceReason, setVarianceReason] = useState<string>('')
    const [allowEmergencyVolumeOverride, setAllowEmergencyVolumeOverride] = useState<boolean>(false)
    const [emergencyVolumeOverrideReason, setEmergencyVolumeOverrideReason] = useState<string>('')
    const [markAsFulfilledWithinTolerance, setMarkAsFulfilledWithinTolerance] = useState<boolean>(false)
    const [selectedBagIds, setSelectedBagIds] = useState<string[]>([])

    const [showRejectModal, setShowRejectModal] = useState<boolean>(false)
    const allocateMutation = useAllocateBags()
    const [allocateResult, setAllocateResult] = useState<AllocateBloodBagsResponse | null>(null)
    const [showSuccessModal, setShowSuccessModal] = useState<boolean>(false)

    const isPendingRequest = requestDetail?.status === 'PENDING'
    const isCurrentRequestReviewed = Boolean(requestDetail && reviewedRequestIds[requestDetail.requestId])
    const canEnterAllocationTab = Boolean(canApprove && isPendingRequest && isCurrentRequestReviewed)

    useEffect(() => {
        if (queueData && queueData.items.length > 0 && selectedRequestId === null) {
            setSelectedRequestId(queueData.items[0].requestId)
        }
    }, [queueData, selectedRequestId])

    useEffect(() => {
        if (requestDetail && requestDetail.items && requestDetail.items.length > 0) {
            const itemWithShortage = requestDetail.items.find((i) => !i.isFulfilled)
            setActiveItemId(
                itemWithShortage ? itemWithShortage.requestItemId : requestDetail.items[0].requestItemId,
            )
        } else {
            setActiveItemId(null)
        }
        setSelectedBagIds([])
        setAllowEmergencyRhOverride(false)
        setEmergencyOverrideReason('')
        setVarianceReason('')
        setAllowEmergencyVolumeOverride(false)
        setEmergencyVolumeOverrideReason('')
        setMarkAsFulfilledWithinTolerance(false)
    }, [requestDetail])

    useEffect(() => {
        if (activeTab === 'allocation' && !canEnterAllocationTab) {
            setActiveTab('review')
        }
    }, [activeTab, canEnterAllocationTab])

    const {
        bags: availableBags,
        loading: bagsLoading,
        isFetching: bagsFetching,
        error: bagsError,
        refetch: refetchBags,
    } = useAvailableBags(
        selectedRequestId,
        activeItemId,
        includeCompatible,
        activeTab === 'allocation' && canEnterAllocationTab,
        allowEmergencyRhOverride,
    )

    useEffect(() => {
        setSelectedBagIds([])
        setVarianceReason('')
        setAllowEmergencyVolumeOverride(false)
        setEmergencyVolumeOverrideReason('')
        setMarkAsFulfilledWithinTolerance(false)
    }, [activeItemId, includeCompatible, allowEmergencyRhOverride])

    const currentItem: BloodRequestItemDetailDto | null = useMemo(() => {
        if (!requestDetail || !requestDetail.items || !activeItemId) return null
        return requestDetail.items.find((i) => i.requestItemId === activeItemId) || null
    }, [requestDetail, activeItemId])

    const selectedBagsDetail = useMemo(
        () => availableBags.filter((b) => selectedBagIds.includes(b.bagId)),
        [availableBags, selectedBagIds],
    )

    const volumeEvaluation = useMemo(() => {
        if (!currentItem || selectedBagsDetail.length === 0) return null
        return evaluateAllocationVolume(
            currentItem.requestedVolumeMl,
            currentItem.allocatedVolumeMl,
            selectedBagsDetail.map((b) => b.volumeMl),
            currentItem.componentCode,
            requestDetail?.urgencyLevel,
        )
    }, [currentItem, selectedBagsDetail, requestDetail?.urgencyLevel])

    useEffect(() => {
        if (!volumeEvaluation?.canConfirmWithinTolerance) {
            setMarkAsFulfilledWithinTolerance(false)
        }
        if (!volumeEvaluation?.isHardBlocked) {
            setAllowEmergencyVolumeOverride(false)
            setEmergencyVolumeOverrideReason('')
        }
    }, [volumeEvaluation?.canConfirmWithinTolerance, volumeEvaluation?.isHardBlocked])

    const emergencyCount = useMemo(() => {
        if (!queueData || !queueData.items) return 0
        return queueData.items.filter((item) => item.urgencyLevel === 'EMERGENCY').length
    }, [queueData])

    const handleToggleBag = (bagId: string) => {
        if (!canApprove || !isPendingRequest) return
        if (selectedBagIds.includes(bagId)) {
            setSelectedBagIds((prev) => prev.filter((id) => id !== bagId))
        } else {
            setSelectedBagIds((prev) => [...prev, bagId])
        }
    }

    const handleConfirmAllocate = () => {
        if (!canApprove) {
            message.error('Bạn không có quyền điều phối hoặc giữ chỗ túi máu.')
            return
        }
        if (!isPendingRequest) {
            message.warning('Chỉ có thể giữ chỗ túi máu cho phiếu đang ở trạng thái PENDING.')
            return
        }
        if (!selectedRequestId || !activeItemId || selectedBagIds.length === 0 || !currentItem) {
            message.warning('Vui lòng chọn ít nhất 1 túi máu để giữ chỗ.')
            return
        }

        const usesRhOverride = selectedBagsDetail.some((b) => b.compatibilityTier === 'EMERGENCY_RH_OVERRIDE')
        const trimmedRhReason = emergencyOverrideReason.trim()
        if (usesRhOverride && trimmedRhReason.length < 5) {
            message.warning('Vui lòng nhập lý do & xác nhận bác sĩ (tối thiểu 5 ký tự) cho ngoại lệ cấp cứu Rh(D).')
            return
        }

        const trimmedVarianceReason = varianceReason.trim()
        const trimmedVolOverrideReason = emergencyVolumeOverrideReason.trim()

        if (volumeEvaluation?.isHardBlocked) {
            if (!allowEmergencyVolumeOverride) {
                message.error(volumeEvaluation.message)
                return
            }
            if (requestDetail?.urgencyLevel !== 'EMERGENCY') {
                message.error('Chỉ phiếu Cấp cứu (EMERGENCY) mới được dùng ngoại lệ vượt ngưỡng thể tích.')
                return
            }
            if (trimmedVolOverrideReason.length < 5) {
                message.warning('Vui lòng nhập lý do & xác nhận bác sĩ (tối thiểu 5 ký tự) cho ngoại lệ vượt ngưỡng thể tích cấp cứu.')
                return
            }
        } else if (volumeEvaluation?.requiresReason && trimmedVarianceReason.length < 3) {
            message.warning('Vui lòng chọn hoặc nhập lý do chênh lệch thể tích (tối thiểu 3 ký tự) trước khi xác nhận.')
            return
        }

        const addedVolumeMl = selectedBagsDetail.reduce((sum, b) => sum + b.volumeMl, 0)
        const totalAfterMl = currentItem.allocatedVolumeMl + addedVolumeMl

        Modal.confirm({
            title: 'Xác nhận giữ chỗ túi máu',
            icon: <ExclamationCircleOutlined style={{ color: 'var(--c-success)' }} />,
            content: (
                <div style={{ marginTop: 10 }}>
                    <p>
                        Bạn đang xác nhận giữ chỗ <strong>{selectedBagIds.length} túi máu ({formatMl(addedVolumeMl)})</strong> cho dòng y lệnh{' '}
                        <strong>{currentItem.componentName}</strong> của phiếu{' '}
                        <strong>{requestDetail?.requestCode}</strong> (tổng sau giữ chỗ:{' '}
                        <strong>{formatMl(totalAfterMl)} / {formatMl(currentItem.requestedVolumeMl)}</strong>):
                    </p>
                    <ul style={{ paddingLeft: 20, maxHeight: 120, overflowY: 'auto' }}>
                        {selectedBagsDetail.map((b) => (
                            <li key={b.bagId}>
                                <code>{b.barcode}</code> ({b.bloodType} - {b.volumeMl} ml)
                                {b.requiresAntiDProphylaxis ? ' [Cảnh báo Anti-D]' : ''}
                            </li>
                        ))}
                    </ul>
                    {markAsFulfilledWithinTolerance && (
                        <Alert
                            type="info"
                            showIcon
                            style={{ marginTop: 8 }}
                            message="Chốt đủ dòng y lệnh theo quy cách túi kín"
                        />
                    )}
                    {!volumeEvaluation?.isHardBlocked && trimmedVarianceReason && (
                        <Alert
                            type="warning"
                            showIcon
                            style={{ marginTop: 8 }}
                            message="Lý do chênh lệch thể tích (lưu Audit Log)"
                            description={trimmedVarianceReason}
                        />
                    )}
                    {volumeEvaluation?.isHardBlocked && allowEmergencyVolumeOverride && (
                        <Alert
                            type="error"
                            showIcon
                            style={{ marginTop: 8 }}
                            message="Đang áp dụng ngoại lệ vượt ngưỡng thể tích Cấp cứu (Tầng 3)"
                            description={trimmedVolOverrideReason}
                        />
                    )}
                    {usesRhOverride && (
                        <Alert
                            type="warning"
                            showIcon
                            style={{ marginTop: 8 }}
                            message="Đang áp dụng ngoại lệ cấp cứu Rh(D)"
                            description={trimmedRhReason}
                        />
                    )}
                </div>
            ),
            okText: 'Xác nhận giữ chỗ',
            cancelText: 'Hủy bỏ',
            onOk: async () => {
                try {
                    const res = await allocateMutation.mutateAsync({
                        requestId: selectedRequestId,
                        requestItemId: activeItemId,
                        data: {
                            bagIds: selectedBagIds,
                            allowEmergencyRhOverride: usesRhOverride,
                            emergencyOverrideReason: usesRhOverride ? trimmedRhReason : undefined,
                            varianceReason:
                                !volumeEvaluation?.isHardBlocked && trimmedVarianceReason
                                    ? trimmedVarianceReason
                                    : undefined,
                            allowEmergencyVolumeOverride:
                                Boolean(volumeEvaluation?.isHardBlocked && allowEmergencyVolumeOverride),
                            emergencyVolumeOverrideReason:
                                volumeEvaluation?.isHardBlocked && allowEmergencyVolumeOverride
                                    ? trimmedVolOverrideReason
                                    : undefined,
                            markAsFulfilledWithinTolerance: Boolean(
                                volumeEvaluation?.canConfirmWithinTolerance && markAsFulfilledWithinTolerance,
                            ),
                        },
                    })
                    setSelectedBagIds([])
                    setVarianceReason('')
                    setAllowEmergencyVolumeOverride(false)
                    setEmergencyVolumeOverrideReason('')
                    setMarkAsFulfilledWithinTolerance(false)
                    setAllocateResult(res)
                    setShowSuccessModal(true)
                } catch (err: unknown) {
                    const msg =
                        (err as { response?: { data?: { message?: string } } })?.response?.data?.message ||
                        (err instanceof Error ? err.message : 'Giữ chỗ túi máu không thành công.')
                    message.error(msg)
                    refetchBags()
                }
            },
        })
    }

    return (
        <PageContainer className="coordination-queue-page">
            <PageHeader
                breadcrumb={[{ title: 'Kho máu' }, { title: 'Hàng đợi yêu cầu máu' }]}
                title="Hàng đợi yêu cầu máu"
                subtitle="Thẩm định yêu cầu, chọn và giữ chỗ túi máu cho các phiếu đang chờ xử lý."
                extra={
                    <Space size={12}>
                        {emergencyCount > 0 && (
                            <StatusPill tone="danger" pulse>
                                {emergencyCount} Cấp cứu đang chờ
                            </StatusPill>
                        )}
                        <Button
                            icon={<ReloadOutlined spin={queueLoading || queueFetching || detailFetching || bagsFetching} />}
                            onClick={() => {
                                refetchQueue()
                                if (selectedRequestId) refetchDetail()
                                if (activeTab === 'allocation' && canEnterAllocationTab) {
                                    refetchBags()
                                }
                            }}
                            size="small"
                        >
                            Làm mới
                        </Button>
                    </Space>
                }
            />

            <div className="queue-split-layout">
                <QueueSidebar
                    data={queueData}
                    loading={queueLoading}
                    error={queueError}
                    filter={filter}
                    selectedRequestId={selectedRequestId}
                    onFilterChange={setFilter}
                    onSelectRequest={(requestId) => {
                        setSelectedRequestId(requestId)
                        setActiveTab('review')
                    }}
                />

                <div className="queue-detail-card">
                    {detailLoading && !requestDetail && <Skeleton active paragraph={{ rows: 10 }} />}

                    {detailError && (
                        <Alert
                            message="Lỗi tải chi tiết phiếu"
                            description={detailError}
                            type="error"
                            showIcon
                        />
                    )}

                    {!selectedRequestId && !detailLoading && (
                        <Empty
                            description="Vui lòng chọn một phiếu yêu cầu từ danh sách bên trái để thẩm định và điều phối."
                            image={Empty.PRESENTED_IMAGE_SIMPLE}
                        />
                    )}

                    {requestDetail && (
                        <>
                            <div className="detail-header-panel">
                                <div className="detail-dept-tag">
                                    {requestDetail.departmentName || 'Khoa lâm sàng'}
                                </div>
                                <div className="detail-code-row">
                                    <span className="detail-request-code">{requestDetail.requestCode}</span>
                                    <UrgencyTag level={requestDetail.urgencyLevel} />
                                    <StatusPill tone={getStatusTone(requestDetail.status)}>
                                        {getStatusMeta(requestDetail.status).label}
                                    </StatusPill>
                                    {requestDetail.issuanceMode && requestDetail.issuanceMode !== 'FULL_CROSSMATCH' && (
                                        <StatusPill tone={getIssuanceModeMeta(requestDetail.issuanceMode).tone} dot={false}>
                                            {getIssuanceModeMeta(requestDetail.issuanceMode).shortLabel}
                                        </StatusPill>
                                    )}
                                </div>
                                <div className="detail-patient-summary">
                                    {requestDetail.patientName} - Nhóm máu{' '}
                                    {requestDetail.patientBloodType && requestDetail.patientRh
                                        ? formatBloodGroup(requestDetail.patientBloodType, requestDetail.patientRh)
                                        : 'Chưa rõ (Cấp cứu)'}{' '}
                                    - Tổng {formatMl(requestDetail.totalRequestedVolumeMl)} (đã giữ{' '}
                                    {formatMl(requestDetail.totalAllocatedVolumeMl)} - {requestDetail.totalAllocatedUnits} túi)
                                </div>
                            </div>

                            <div className="workspace-tabs">
                                <button
                                    type="button"
                                    className={`workspace-tab-btn ${activeTab === 'review' ? 'is-active' : ''}`}
                                    onClick={() => setActiveTab('review')}
                                >
                                    Thẩm định phiếu yêu cầu
                                </button>
                                <Can do={PERMISSIONS.BLOOD_REQUEST_APPROVE}>
                                    <button
                                        type="button"
                                        className={`workspace-tab-btn ${activeTab === 'allocation' ? 'is-active' : ''}`}
                                        disabled={!canEnterAllocationTab}
                                        title={
                                            !isPendingRequest
                                                ? 'Chỉ điều phối được phiếu ở trạng thái PENDING'
                                                : !isCurrentRequestReviewed
                                                  ? 'Vui lòng thẩm định thông tin và nhấn "Tiến hành điều phối" trước khi chọn túi máu'
                                                  : undefined
                                        }
                                        onClick={() => {
                                            if (canEnterAllocationTab) {
                                                setActiveTab('allocation')
                                            }
                                        }}
                                    >
                                        Chọn &amp; giữ chỗ túi máu
                                    </button>
                                </Can>
                            </div>

                            {activeTab === 'review' && (
                                <RequestReviewTab
                                    requestDetail={requestDetail}
                                    canApprove={canApprove}
                                    isPendingRequest={isPendingRequest}
                                    onReject={() => setShowRejectModal(true)}
                                    onProceedToAllocation={() => {
                                        if (!requestDetail || !isPendingRequest) return
                                        setReviewedRequestIds((prev) => ({
                                            ...prev,
                                            [requestDetail.requestId]: true,
                                        }))
                                        setActiveTab('allocation')
                                    }}
                                />
                            )}

                            {activeTab === 'allocation' && canEnterAllocationTab && (
                                <RequestAllocationTab
                                    requestDetail={requestDetail}
                                    activeItemId={activeItemId}
                                    currentItem={currentItem}
                                    includeCompatible={includeCompatible}
                                    allowEmergencyRhOverride={allowEmergencyRhOverride}
                                    emergencyOverrideReason={emergencyOverrideReason}
                                    volumeEvaluation={volumeEvaluation}
                                    varianceReason={varianceReason}
                                    allowEmergencyVolumeOverride={allowEmergencyVolumeOverride}
                                    emergencyVolumeOverrideReason={emergencyVolumeOverrideReason}
                                    markAsFulfilledWithinTolerance={markAsFulfilledWithinTolerance}
                                    availableBags={availableBags}
                                    bagsLoading={bagsLoading}
                                    bagsError={bagsError}
                                    selectedBagIds={selectedBagIds}
                                    canApprove={canApprove}
                                    isPendingRequest={isPendingRequest}
                                    allocateSubmitting={allocateMutation.isPending}
                                    onSelectItem={setActiveItemId}
                                    onToggleCompatible={setIncludeCompatible}
                                    onToggleEmergencyRhOverride={(val) => {
                                        setAllowEmergencyRhOverride(val)
                                        if (!val) setEmergencyOverrideReason('')
                                    }}
                                    onEmergencyOverrideReasonChange={setEmergencyOverrideReason}
                                    onVarianceReasonChange={setVarianceReason}
                                    onToggleEmergencyVolumeOverride={(val) => {
                                        setAllowEmergencyVolumeOverride(val)
                                        if (!val) setEmergencyVolumeOverrideReason('')
                                    }}
                                    onEmergencyVolumeOverrideReasonChange={setEmergencyVolumeOverrideReason}
                                    onToggleMarkAsFulfilledWithinTolerance={setMarkAsFulfilledWithinTolerance}
                                    onToggleBag={handleToggleBag}
                                    onConfirmAllocate={handleConfirmAllocate}
                                />
                            )}
                        </>
                    )}
                </div>
            </div>

            <RejectRequestModal
                visible={showRejectModal}
                request={requestDetail}
                onClose={() => setShowRejectModal(false)}
                onSuccess={() => setActiveTab('review')}
            />

            <AllocateSuccessModal
                visible={showSuccessModal}
                result={allocateResult}
                onClose={() => {
                    setShowSuccessModal(false)
                    if (allocateResult?.requestStatus !== 'PENDING') {
                        setActiveTab('review')
                    }
                }}
            />
        </PageContainer>
    )
}
