import { Alert, Button, Checkbox, Empty, Input, Progress, Skeleton, Switch, Tooltip } from 'antd'
import { CheckCircleOutlined, WarningOutlined } from '@ant-design/icons'
import { BloodGroupTag, StatusPill } from '@/shared/components'
import {
    EXCESS_VARIANCE_REASONS,
    formatMl,
    PARTIAL_VARIANCE_REASONS,
    PEDIATRIC_REQUEST_THRESHOLD_ML,
    type AllocationVolumeEvaluation,
} from '@/shared/utils/volumePolicy'
import type {
    AvailableBloodBagDto,
    BloodRequestDetailDto,
    BloodRequestItemDetailDto,
    CompatibilityTier,
} from '../../types'

interface RequestAllocationTabProps {
    requestDetail: BloodRequestDetailDto
    activeItemId: string | null
    currentItem: BloodRequestItemDetailDto | null
    includeCompatible: boolean
    allowEmergencyRhOverride: boolean
    emergencyOverrideReason: string
    volumeEvaluation: AllocationVolumeEvaluation | null
    varianceReason: string
    allowEmergencyVolumeOverride: boolean
    emergencyVolumeOverrideReason: string
    markAsFulfilledWithinTolerance: boolean
    availableBags: AvailableBloodBagDto[]
    bagsLoading: boolean
    bagsError: string | null
    selectedBagIds: string[]
    canApprove: boolean
    isPendingRequest: boolean
    allocateSubmitting: boolean
    onSelectItem: (itemId: string) => void
    onToggleCompatible: (val: boolean) => void
    onToggleEmergencyRhOverride: (val: boolean) => void
    onEmergencyOverrideReasonChange: (val: string) => void
    onVarianceReasonChange: (val: string) => void
    onToggleEmergencyVolumeOverride: (val: boolean) => void
    onEmergencyVolumeOverrideReasonChange: (val: string) => void
    onToggleMarkAsFulfilledWithinTolerance: (val: boolean) => void
    onToggleBag: (bagId: string) => void
    onConfirmAllocate: () => void
}

function getTierBadge(tier: CompatibilityTier | undefined, isExactMatch: boolean): {
    label: string
    tone: 'info' | 'purple' | 'warning' | 'danger'
} {
    switch (tier) {
        case 'EXACT_MATCH':
            return { label: 'Trùng nhóm', tone: 'info' }
        case 'MAJOR_COMPATIBLE':
            return { label: 'Hòa hợp chính', tone: 'purple' }
        case 'MINOR_COMPATIBLE_WARNING':
            return { label: 'Tương thích thứ yếu', tone: 'warning' }
        case 'EMERGENCY_RH_OVERRIDE':
            return { label: 'Ngoại lệ Rh cấp cứu', tone: 'danger' }
        default:
            return isExactMatch
                ? { label: 'Trùng nhóm', tone: 'info' }
                : { label: 'Hòa hợp an toàn', tone: 'purple' }
    }
}

function isNearExpiry(expiresAt: string): boolean {
    const diffDays = (new Date(expiresAt).getTime() - Date.now()) / (1000 * 3600 * 24)
    return diffDays >= 0 && diffDays <= 7
}

function resolveSeverityColor(evalResult: AllocationVolumeEvaluation | null): string {
    if (!evalResult) return 'var(--c-text-muted)'
    switch (evalResult.severity) {
        case 'Optimal':
            return 'var(--c-success)'
        case 'PartialWarning':
        case 'ExcessWarning':
            return 'var(--c-warning)'
        case 'HighExcessWarning':
            return '#ea580c'
        case 'HardBlock':
            return 'var(--c-danger)'
    }
}

export default function RequestAllocationTab({
    requestDetail,
    activeItemId,
    currentItem,
    includeCompatible,
    allowEmergencyRhOverride,
    emergencyOverrideReason,
    volumeEvaluation,
    varianceReason,
    allowEmergencyVolumeOverride,
    emergencyVolumeOverrideReason,
    markAsFulfilledWithinTolerance,
    availableBags,
    bagsLoading,
    bagsError,
    selectedBagIds,
    canApprove,
    isPendingRequest,
    allocateSubmitting,
    onSelectItem,
    onToggleCompatible,
    onToggleEmergencyRhOverride,
    onEmergencyOverrideReasonChange,
    onVarianceReasonChange,
    onToggleEmergencyVolumeOverride,
    onEmergencyVolumeOverrideReasonChange,
    onToggleMarkAsFulfilledWithinTolerance,
    onToggleBag,
    onConfirmAllocate,
}: RequestAllocationTabProps) {
    const isUnknownBloodGroup = !requestDetail.patientBloodType || !requestDetail.patientRh
    const canOfferEmergencyRhOverride =
        requestDetail.urgencyLevel === 'EMERGENCY' &&
        (requestDetail.patientRh === 'NEGATIVE' || isUnknownBloodGroup) &&
        (currentItem?.componentCode === 'PRBC' || currentItem?.componentCode === 'WB')

    const isItemFulfilled = Boolean(currentItem?.isFulfilled)
    const remainingVolumeMl = currentItem?.remainingVolumeMl ?? 0
    const selectedVolumeMl = availableBags
        .filter((b) => selectedBagIds.includes(b.bagId))
        .reduce((sum, b) => sum + b.volumeMl, 0)
    const projectedTotalMl = (currentItem?.allocatedVolumeMl ?? 0) + selectedVolumeMl
    const requestedVolumeMl = currentItem?.requestedVolumeMl ?? 0
    const progressPercent =
        requestedVolumeMl > 0 ? Math.min(100, Math.round((projectedTotalMl / requestedVolumeMl) * 100)) : 0

    const isFfp = (currentItem?.componentCode || '').toUpperCase() === 'FFP'
    const isPediatricVolume =
        requestedVolumeMl > 0 && requestedVolumeMl <= PEDIATRIC_REQUEST_THRESHOLD_ML

    const isBlockedByTier1 = Boolean(
        volumeEvaluation?.isHardBlocked && !allowEmergencyVolumeOverride,
    )
    const canShowBagList =
        !isItemFulfilled || requestDetail.urgencyLevel === 'EMERGENCY'

    const variancePresets =
        volumeEvaluation?.severity === 'PartialWarning'
            ? PARTIAL_VARIANCE_REASONS
            : EXCESS_VARIANCE_REASONS

    return (
        <div className="allocation-panel">
            {requestDetail.items && requestDetail.items.length > 1 && (
                <div>
                    <div
                        style={{
                            fontSize: 'var(--text-sm)',
                            fontWeight: 600,
                            color: 'var(--c-text-secondary)',
                            marginBottom: 6,
                        }}
                    >
                        Chọn dòng chế phẩm cần điều phối:
                    </div>
                    <div className="item-selector-bar">
                        {requestDetail.items.map((it) => {
                            const isActive = activeItemId === it.requestItemId
                            return (
                                <button
                                    key={it.requestItemId}
                                    type="button"
                                    className={`item-pill-btn ${isActive ? 'is-active' : ''}`}
                                    onClick={() => onSelectItem(it.requestItemId)}
                                >
                                    <span>{it.componentName}</span>
                                    <StatusPill tone={!it.isFulfilled ? 'danger' : 'success'} dot={false}>
                                        {!it.isFulfilled
                                            ? `Thiếu ${formatMl(it.remainingVolumeMl)}`
                                            : 'Đã đủ'}
                                    </StatusPill>
                                </button>
                            )
                        })}
                    </div>
                </div>
            )}

            <div className="allocation-controls-row" style={{ flexDirection: 'column', alignItems: 'stretch', gap: 10 }}>
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8 }}>
                    <span style={{ fontSize: 'var(--text-sm)', color: 'var(--c-text-secondary)' }}>
                        Chế phẩm:{' '}
                        <strong style={{ color: 'var(--c-text)' }}>
                            {currentItem?.componentName}
                        </strong>{' '}
                        - Yêu cầu: <strong>{formatMl(requestedVolumeMl)}</strong> - Đã giữ:{' '}
                        <strong>{formatMl(currentItem?.allocatedVolumeMl)}</strong> ({currentItem?.allocatedUnits ?? 0} túi) - Còn thiếu:{' '}
                        <strong
                            style={{
                                color: !isItemFulfilled ? 'var(--c-danger)' : 'var(--c-success)',
                            }}
                        >
                            {isItemFulfilled ? 'Đã đủ' : formatMl(remainingVolumeMl)}
                        </strong>
                    </span>

                    <div className="compatibility-toggle">
                        <span>Bao gồm túi tương thích an toàn:</span>
                        <Switch
                            checked={includeCompatible}
                            onChange={onToggleCompatible}
                            size="small"
                        />
                    </div>
                </div>

                {requestedVolumeMl > 0 && (
                    <Progress
                        percent={progressPercent}
                        size="small"
                        strokeColor={
                            volumeEvaluation
                                ? resolveSeverityColor(volumeEvaluation)
                                : isItemFulfilled
                                  ? '#16a34a'
                                  : '#2563eb'
                        }
                        format={() =>
                            `${formatMl(projectedTotalMl)} / ${formatMl(requestedVolumeMl)}`
                        }
                    />
                )}
            </div>

            {isUnknownBloodGroup && (
                <Alert
                    type="error"
                    showIcon
                    message="Phiếu Tối khẩn chưa rõ nhóm máu (Chế độ cấp ngay - CHƯA HÒA HỢP)"
                    description="Với Hồng cầu / Máu toàn phần: hệ thống ưu tiên nhóm O Rh(-) (bắt buộc cho nữ dưới 50 tuổi hoặc chưa rõ tuổi/giới tính; có thể mở túi tương thích để lấy O Rh(+) cho nam hoặc nữ từ 50 tuổi trở lên). Với Huyết tương / Tiểu cầu: hệ thống lọc nhóm AB."
                />
            )}

            {isFfp && (
                <Alert
                    type="info"
                    showIcon
                    message="Lưu ý Huyết tương đông lạnh (FFP)"
                    description="Chỉ rã đông đúng số túi bàn giao ngay - tuyệt đối không cấp đông lại sau khi rã đông và tổng thời gian từ khi rã đông xong đến khi truyền xong không quá 6 giờ."
                />
            )}

            {isPediatricVolume && (
                <Alert
                    type="info"
                    showIcon
                    message={`Yêu cầu thể tích nhỏ (≤ ${PEDIATRIC_REQUEST_THRESHOLD_ML} ml - nghi ngờ đối tượng Nhi khoa)`}
                    description="Ưu tiên chọn túi chia nhi / túi thể tích nhỏ. Hệ thống chặn cứng túi ≥ 250 ml để phòng quá tải tuần hoàn (TACO)."
                />
            )}

            {canOfferEmergencyRhOverride && (
                <div
                    style={{
                        display: 'grid',
                        gap: 8,
                        padding: 12,
                        borderRadius: 8,
                        border: '1px solid var(--c-warning)',
                        background: 'var(--c-surface-muted)',
                    }}
                >
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 12 }}>
                        <span style={{ fontSize: 'var(--text-sm)', fontWeight: 600 }}>
                            Ngoại lệ cấp cứu Rh(D): cho phép chọn hồng cầu Rh(+) cho bệnh nhân Rh(-)
                        </span>
                        <Switch
                            checked={allowEmergencyRhOverride}
                            onChange={onToggleEmergencyRhOverride}
                            size="small"
                        />
                    </div>
                    {allowEmergencyRhOverride && (
                        <Input
                            placeholder="Nhập xác nhận bác sĩ & đối tượng (nam hoặc nữ > 50 tuổi)..."
                            maxLength={255}
                            value={emergencyOverrideReason}
                            onChange={(e) => onEmergencyOverrideReasonChange(e.target.value)}
                        />
                    )}
                </div>
            )}

            {isItemFulfilled && (
                <Alert
                    type="success"
                    showIcon
                    message="Dòng y lệnh này đã được giữ chỗ đạt thể tích yêu cầu."
                    description={
                        currentItem?.isFulfilledWithinTolerance
                            ? 'Đã chốt đủ theo quy cách túi kín. Bạn có thể chọn dòng chế phẩm khác nếu phiếu còn thiếu.'
                            : 'Không cần giữ chỗ thêm. Bạn có thể chọn dòng chế phẩm khác nếu phiếu còn thiếu.'
                    }
                />
            )}

            {bagsError && (
                <Alert
                    type="error"
                    showIcon
                    message="Không thể tải danh sách túi máu khả dụng"
                    description={bagsError}
                />
            )}

            {bagsLoading && <Skeleton active paragraph={{ rows: 4 }} />}

            {!bagsLoading && !bagsError && availableBags.length === 0 && !isItemFulfilled && (
                <Empty
                    description="Không có túi máu khả dụng nào trong kho khớp với điều kiện hiện tại."
                    image={Empty.PRESENTED_IMAGE_SIMPLE}
                >
                    {!includeCompatible && (
                        <Button size="small" onClick={() => onToggleCompatible(true)}>
                            Tìm cả túi hòa hợp an toàn
                        </Button>
                    )}
                </Empty>
            )}

            {!bagsLoading && availableBags.length > 0 && canShowBagList && !isItemFulfilled && (
                <div className="available-bags-list">
                    {availableBags.map((bag) => {
                        const isChecked = selectedBagIds.includes(bag.bagId)
                        const nearExpiry = isNearExpiry(bag.expiresAt)

                        return (
                            <div
                                key={bag.bagId}
                                className={`bag-card-row ${isChecked ? 'is-checked' : ''}`}
                                onClick={() => onToggleBag(bag.bagId)}
                            >
                                <div className="bag-card-left">
                                    <Checkbox
                                        checked={isChecked}
                                        onChange={() => onToggleBag(bag.bagId)}
                                        onClick={(e) => e.stopPropagation()}
                                    />
                                    <div>
                                        <div className="bag-barcode">{bag.barcode}</div>
                                        <div className="bag-meta-info">
                                            <strong>{bag.volumeMl} ml</strong>
                                            <span>-</span>
                                            <span className={nearExpiry ? 'is-expiring' : ''}>
                                                HSD: {new Date(bag.expiresAt).toLocaleDateString('vi-VN')}
                                            </span>
                                            {bag.locationName && (
                                                <>
                                                    <span>-</span>
                                                    <span>Vị trí: {bag.locationName}</span>
                                                </>
                                            )}
                                        </div>
                                    </div>
                                </div>

                                <div className="bag-card-right">
                                    <BloodGroupTag value={bag.bloodType} size="sm" />
                                    {(() => {
                                        const tier = getTierBadge(bag.compatibilityTier, bag.isExactMatch)
                                        return (
                                            <Tooltip title={bag.compatibilityWarning || undefined}>
                                                <span>
                                                    <StatusPill tone={tier.tone} dot={false}>
                                                        {tier.label}
                                                    </StatusPill>
                                                </span>
                                            </Tooltip>
                                        )
                                    })()}
                                    {bag.requiresAntiDProphylaxis && (
                                        <Tooltip title={bag.compatibilityWarning || 'Cân nhắc dự phòng Anti-D cho bệnh nhân Rh(-)'}>
                                            <span>
                                                <StatusPill tone="warning" dot={false}>
                                                    <WarningOutlined /> Anti-D
                                                </StatusPill>
                                            </span>
                                        </Tooltip>
                                    )}
                                    <StatusPill tone="success">Khả dụng</StatusPill>
                                </div>
                            </div>
                        )
                    })}
                </div>
            )}

            {/* Đánh giá thể tích 3 tầng trực tiếp khi KTV chọn túi */}
            {volumeEvaluation && selectedBagIds.length > 0 && (
                <div style={{ display: 'grid', gap: 10 }}>
                    {volumeEvaluation.severity === 'Optimal' && (
                        <Alert
                            type="success"
                            showIcon
                            message="Đạt chuẩn thể tích"
                            description={
                                <div style={{ display: 'grid', gap: 8 }}>
                                    <span>{volumeEvaluation.message}</span>
                                    {volumeEvaluation.canConfirmWithinTolerance && (
                                        <Checkbox
                                            checked={markAsFulfilledWithinTolerance}
                                            onChange={(e) =>
                                                onToggleMarkAsFulfilledWithinTolerance(e.target.checked)
                                            }
                                        >
                                            <strong>Chốt đủ dòng y lệnh theo quy cách túi kín</strong> (không cần chọn thêm túi gây dư thể tích)
                                        </Checkbox>
                                    )}
                                </div>
                            }
                        />
                    )}

                    {(volumeEvaluation.severity === 'PartialWarning' ||
                        volumeEvaluation.severity === 'ExcessWarning' ||
                        volumeEvaluation.severity === 'HighExcessWarning') && (
                        <Alert
                            type="warning"
                            showIcon
                            style={
                                volumeEvaluation.severity === 'HighExcessWarning'
                                    ? { borderColor: '#ea580c', background: '#fff7ed' }
                                    : undefined
                            }
                            message={
                                volumeEvaluation.severity === 'PartialWarning'
                                    ? 'Cảnh báo giữ chỗ từng phần / thiếu thể tích'
                                    : volumeEvaluation.severity === 'HighExcessWarning'
                                      ? 'Cảnh báo mức cao: Thể tích chọn vượt ngưỡng nhiều'
                                      : 'Cảnh báo thừa thể tích ngoài biên độ chuẩn'
                            }
                            description={
                                <div style={{ display: 'grid', gap: 8 }}>
                                    <span>{volumeEvaluation.message}</span>
                                    <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6 }}>
                                        {variancePresets.map((preset) => (
                                            <Button
                                                key={preset}
                                                size="small"
                                                type={varianceReason === preset ? 'primary' : 'default'}
                                                ghost={varianceReason === preset}
                                                onClick={() => onVarianceReasonChange(preset)}
                                            >
                                                {preset}
                                            </Button>
                                        ))}
                                    </div>
                                    <Input
                                        placeholder="Chọn gợi ý trên hoặc nhập lý do xác nhận..."
                                        maxLength={255}
                                        value={varianceReason}
                                        onChange={(e) => onVarianceReasonChange(e.target.value)}
                                    />
                                </div>
                            }
                        />
                    )}

                    {volumeEvaluation.isHardBlocked && (
                        <Alert
                            type="error"
                            showIcon
                            message="Chặn giữ chỗ vượt ngưỡng an toàn"
                            description={
                                <div style={{ display: 'grid', gap: 8 }}>
                                    <span>{volumeEvaluation.message}</span>
                                    {volumeEvaluation.canEmergencyOverride && (
                                        <div
                                            style={{
                                                display: 'grid',
                                                gap: 8,
                                                padding: 10,
                                                borderRadius: 6,
                                                border: '1px solid var(--c-danger)',
                                                background: 'var(--c-surface)',
                                            }}
                                        >
                                            <div
                                                style={{
                                                    display: 'flex',
                                                    justifyContent: 'space-between',
                                                    alignItems: 'center',
                                                    gap: 10,
                                                }}
                                            >
                                                <span style={{ fontWeight: 600 }}>
                                                    Ngoại lệ Cấp cứu: Xác nhận vượt ngưỡng thể tích
                                                </span>
                                                <Switch
                                                    size="small"
                                                    checked={allowEmergencyVolumeOverride}
                                                    onChange={onToggleEmergencyVolumeOverride}
                                                />
                                            </div>
                                            {allowEmergencyVolumeOverride && (
                                                <Input
                                                    placeholder="Nhập lý do cấp cứu & xác nhận bác sĩ (tối thiểu 5 ký tự)..."
                                                    maxLength={255}
                                                    value={emergencyVolumeOverrideReason}
                                                    onChange={(e) =>
                                                        onEmergencyVolumeOverrideReasonChange(e.target.value)
                                                    }
                                                />
                                            )}
                                        </div>
                                    )}
                                </div>
                            }
                        />
                    )}
                </div>
            )}

            <div className="allocation-footer">
                <span className="allocation-counter-text">
                    Đang chọn{' '}
                    <strong style={{ color: resolveSeverityColor(volumeEvaluation) }}>
                        {formatMl(selectedVolumeMl)} ({selectedBagIds.length} túi)
                    </strong>
                    {requestedVolumeMl > 0 && (
                        <>
                            {' '}
                            - Sau giữ chỗ:{' '}
                            <strong>
                                {formatMl(projectedTotalMl)} / {formatMl(requestedVolumeMl)}
                            </strong>
                        </>
                    )}
                </span>

                <Button
                    type="primary"
                    icon={<CheckCircleOutlined />}
                    disabled={
                        !canApprove ||
                        !isPendingRequest ||
                        selectedBagIds.length === 0 ||
                        isItemFulfilled ||
                        isBlockedByTier1
                    }
                    loading={allocateSubmitting}
                    onClick={onConfirmAllocate}
                >
                    Xác nhận giữ chỗ ({selectedBagIds.length} túi - {formatMl(selectedVolumeMl)})
                </Button>
            </div>
        </div>
    )
}
