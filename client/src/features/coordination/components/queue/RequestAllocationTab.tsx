import { Alert, Button, Checkbox, Empty, Skeleton, Switch } from 'antd'
import { CheckCircleOutlined } from '@ant-design/icons'
import { BloodGroupTag, StatusPill } from '@/shared/components'
import type {
    AvailableBloodBagDto,
    BloodRequestDetailDto,
    BloodRequestItemDetailDto,
} from '../../types'

interface RequestAllocationTabProps {
    requestDetail: BloodRequestDetailDto
    activeItemId: string | null
    currentItem: BloodRequestItemDetailDto | null
    remainingUnits: number
    includeCompatible: boolean
    availableBags: AvailableBloodBagDto[]
    bagsLoading: boolean
    bagsError: string | null
    selectedBagIds: string[]
    canApprove: boolean
    isPendingRequest: boolean
    allocateSubmitting: boolean
    onSelectItem: (itemId: string) => void
    onToggleCompatible: (val: boolean) => void
    onToggleBag: (bagId: string) => void
    onConfirmAllocate: () => void
}

function isNearExpiry(expiresAt: string): boolean {
    const diffDays = (new Date(expiresAt).getTime() - Date.now()) / (1000 * 3600 * 24)
    return diffDays >= 0 && diffDays <= 7
}

function resolveCounterColor(selected: number, remaining: number): string {
    if (selected === 0) return 'var(--c-text-muted)'
    if (selected === remaining) return 'var(--c-success)'
    return 'var(--c-urgent)'
}

export default function RequestAllocationTab({
    requestDetail,
    activeItemId,
    currentItem,
    remainingUnits,
    includeCompatible,
    availableBags,
    bagsLoading,
    bagsError,
    selectedBagIds,
    canApprove,
    isPendingRequest,
    allocateSubmitting,
    onSelectItem,
    onToggleCompatible,
    onToggleBag,
    onConfirmAllocate,
}: RequestAllocationTabProps) {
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
                            const shortage = it.requestedUnits - it.allocatedUnits
                            const isActive = activeItemId === it.requestItemId
                            return (
                                <button
                                    key={it.requestItemId}
                                    type="button"
                                    className={`item-pill-btn ${isActive ? 'is-active' : ''}`}
                                    onClick={() => onSelectItem(it.requestItemId)}
                                >
                                    <span>{it.componentName}</span>
                                    <StatusPill tone={shortage > 0 ? 'danger' : 'success'} dot={false}>
                                        {shortage > 0 ? `Thiếu ${shortage}/${it.requestedUnits}` : 'Đã đủ'}
                                    </StatusPill>
                                </button>
                            )
                        })}
                    </div>
                </div>
            )}

            <div className="allocation-controls-row">
                <div>
                    <span style={{ fontSize: 'var(--text-sm)', color: 'var(--c-text-secondary)' }}>
                        Chế phẩm:{' '}
                        <strong style={{ color: 'var(--c-text)' }}>
                            {currentItem?.componentName}
                        </strong>{' '}
                        - Yêu cầu: <strong>{currentItem?.requestedUnits}</strong> túi - Đã
                        giữ: <strong>{currentItem?.allocatedUnits}</strong> túi - Còn thiếu:{' '}
                        <strong
                            style={{
                                color: remainingUnits > 0 ? 'var(--c-danger)' : 'var(--c-success)',
                            }}
                        >
                            {remainingUnits} túi
                        </strong>
                    </span>
                </div>

                <div className="compatibility-toggle">
                    <span>Bao gồm túi tương thích an toàn:</span>
                    <Switch
                        checked={includeCompatible}
                        onChange={onToggleCompatible}
                        size="small"
                    />
                </div>
            </div>

            {remainingUnits <= 0 && (
                <Alert
                    type="success"
                    showIcon
                    message="Dòng y lệnh này đã được giữ chỗ đủ số lượng."
                    description="Không cần giữ chỗ thêm. Bạn có thể chọn dòng chế phẩm khác nếu phiếu còn thiếu."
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

            {!bagsLoading && !bagsError && availableBags.length === 0 && remainingUnits > 0 && (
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

            {!bagsLoading && availableBags.length > 0 && remainingUnits > 0 && (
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
                                            <span>{bag.volumeMl} ml</span>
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
                                    <StatusPill tone={bag.isExactMatch ? 'info' : 'purple'} dot={false}>
                                        {bag.isExactMatch ? 'Trùng nhóm' : 'Hòa hợp an toàn'}
                                    </StatusPill>
                                    <StatusPill tone="success">Khả dụng</StatusPill>
                                </div>
                            </div>
                        )
                    })}
                </div>
            )}

            <div className="allocation-footer">
                <span className="allocation-counter-text">
                    Đã chọn{' '}
                    <span style={{ color: resolveCounterColor(selectedBagIds.length, remainingUnits) }}>
                        {selectedBagIds.length}
                    </span>{' '}
                    / {remainingUnits} túi còn thiếu
                </span>

                <Button
                    type="primary"
                    icon={<CheckCircleOutlined />}
                    disabled={
                        !canApprove ||
                        !isPendingRequest ||
                        selectedBagIds.length === 0 ||
                        remainingUnits <= 0
                    }
                    loading={allocateSubmitting}
                    onClick={onConfirmAllocate}
                >
                    Xác nhận giữ chỗ ({selectedBagIds.length})
                </Button>
            </div>
        </div>
    )
}
