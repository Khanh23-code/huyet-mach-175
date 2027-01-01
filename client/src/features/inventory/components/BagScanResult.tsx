import { useMemo, useState } from 'react'
import { Alert, App, Button, Input, Select } from 'antd'
import { CheckCircleFilled, ClockCircleOutlined, SwapOutlined, WarningOutlined } from '@ant-design/icons'
import Can from '@/features/auth/components/Can'
import { PERMISSIONS } from '@/config/permissions'
import { parseApiError } from '@/services/apiError'
import { useComponentTypes, useStorageLocations } from '../hooks'
import { useTransitionBag } from '../stockHooks'
import { addOffline } from '../offlineQueue'
import { locationOptions, storageHint } from '../format'
import {
    AUTO_STATUSES, COMING_SOON_STATUSES, MANUAL_STATUSES, allowedManualTargets, fmtDateTimeSec,
    getRequiredZoneForBagStatus, isBagMisplacedZone, statusMeta, storageZoneMeta,
} from '../stockFormat'
import { isNetworkError } from '@/shared/utils/network'
import { SectionCard } from '@/shared/components'
import type { ComponentCode } from '../types'
import type { BagScan, BagStatus, RelocatableBag } from '../stockTypes'
import { BagStatusTag, BloodGroupTag } from './StockBadges'
import RelocateBagModal from './RelocateBagModal'

interface Props {
    bag: BagScan
    /** Sau khi chuyển trạng thái thành công: quét lại để làm mới. */
    onChanged: (barcode: string) => void
    /** Lệnh bị mất mạng và đã vào hàng đợi ngoại tuyến. */
    onQueued: () => void
}

const CLINICAL_MANAGED = 'Nghiệp vụ cấp phát / lâm sàng'

/** Dùng `key={barcode + currentStatus}` ở chỗ gọi để reset form khi đổi túi/trạng thái. */
export default function BagScanResult({ bag, onChanged, onQueued }: Props) {
    const { message } = App.useApp()
    const transition = useTransitionBag()
    const { data: locs } = useStorageLocations()
    const { data: componentTypes } = useComponentTypes()

    const targets = useMemo(
        () =>
            allowedManualTargets(bag.currentStatus, bag.isExpired, {
                canUnlock: bag.canUnlock,
                canUnlockToAvailable: bag.canUnlockToAvailable,
            }),
        [bag],
    )
    const next = bag.nextStatus as BagStatus | null | undefined
    const [target, setTarget] = useState<BagStatus | undefined>(next && targets.includes(next) ? next : targets[0])
    const [locationId, setLocationId] = useState<string>()
    const [notes, setNotes] = useState('')
    const [relocating, setRelocating] = useState<RelocatableBag | null>(null)

    const currentZone = bag.locationZone ?? bag.storageLocation?.zone ?? null
    const misplaced = isBagMisplacedZone(bag)
    const targetRequiredZone = target ? getRequiredZoneForBagStatus(target) : null
    const componentCode = (bag.componentTypeCode as ComponentCode) || 'WB'

    const options = [
        ...MANUAL_STATUSES.map((s) => ({ value: s, label: statusMeta(s).label, disabled: !targets.includes(s) })),
        ...(['RESERVED', 'ISSUED'] as BagStatus[]).map((s) => ({
            value: s, label: `${statusMeta(s).label} (${CLINICAL_MANAGED})`, disabled: true,
        })),
    ]

    const locOptions = useMemo(() => {
        if (!targetRequiredZone) return []
        return locationOptions(locs?.items ?? [], componentCode, targetRequiredZone, componentTypes)
    }, [locs, componentCode, targetRequiredZone, componentTypes])

    const needsLocation = target === 'READY_TESTING' || target === 'AVAILABLE' || target === 'LOCKED'
    const locationRequired = Boolean(
        (target === 'READY_TESTING' || target === 'AVAILABLE') &&
            targetRequiredZone &&
            currentZone !== targetRequiredZone,
    )
    const isIssued = bag.currentStatus === 'ISSUED'
    const isProcessed = bag.currentStatus === 'PROCESSED'
    const notesRequired = bag.currentStatus === 'LOCKED'
    // Túi đã tiêu hủy, đã truyền, đã điều chế (PROCESSED), đã xuất kho (ISSUED) hoặc hết hạn không cập nhật thủ công tại màn quét kho.
    const terminal = bag.isDiscarded || bag.currentStatus === 'TRANSFUSED' || isProcessed || bag.isExpired || isIssued
    const canRelocateCurrent = !bag.isDiscarded && !isIssued && bag.currentStatus !== 'TRANSFUSED' && !isProcessed

    const openRelocate = () => {
        setRelocating({
            bagId: bag.bagId,
            barcode: bag.barcode,
            bloodGroup: bag.bloodGroup,
            componentTypeCode: bag.componentTypeCode,
            storageLocationId: bag.storageLocation?.locationId ?? null,
            storageLocationName: bag.storageLocation?.locationName ?? null,
            status: bag.currentStatus,
            locationZone: currentZone,
            requiresZoneRelocation: misplaced,
            blockReasonCode: bag.blockReasonCode ?? null,
            isTtiBlocked: bag.isTtiBlocked ?? false,
        })
    }

    const submit = async () => {
        if (!target || (locationRequired && !locationId) || (notesRequired && !notes.trim())) return
        const body = {
            barcode: bag.barcode,
            targetStatus: target,
            storageLocationId: needsLocation ? locationId : undefined,
            notes: notes.trim() || undefined,
            expectedCurrentStatus: bag.currentStatus as BagStatus,
            expectedRowVersion: bag.rowVersion,
        }
        try {
            const r = await transition.mutateAsync(body)
            message.success(r.message || `Đã chuyển sang "${r.currentStatusLabel}"`)
            onChanged(bag.barcode)
        } catch (e) {
            if (isNetworkError(e)) {
                const queued = addOffline(body)
                if (queued === 'blocked') {
                    message.error('Không thể đưa lệnh này vào hàng đợi ngoại tuyến.')
                    return
                }
                message.warning(
                    queued === 'replaced'
                        ? 'Mất kết nối: đã cập nhật lệnh ngoại tuyến cho túi máu này (cần xác nhận gửi lại khi có mạng).'
                        : 'Mất kết nối: đã lưu lệnh vào hàng đợi ngoại tuyến (cần xác nhận gửi lại khi có mạng).',
                )
                onQueued()
            } else {
                message.error(parseApiError(e).message)
            }
        }
    }

    const nextHint = (() => {
        if (!next || terminal) return null
        if (AUTO_STATUSES.includes(next))
            return `Bước kế tiếp "${bag.nextStatusLabel ?? statusMeta(next).label}" được cập nhật tự động ${next === 'PROCESSED' ? 'khi điều chế chế phẩm' : 'khi có kết quả xét nghiệm'}, không cập nhật thủ công tại đây.`
        if (COMING_SOON_STATUSES.includes(next))
            return `Bước kế tiếp "${bag.nextStatusLabel ?? statusMeta(next).label}" thuộc luồng cấp phát hoặc lâm sàng, được cập nhật tự động qua phiên bàn giao / truyền máu.`
        return null
    })()

    return (
        <SectionCard bodyClassName="scan-result">
            <div className="scan-result__head">
                <div>
                    <div className="inv-mono scan-result__code">{bag.barcode}</div>
                    <div className="stk-muted">{bag.componentType} - {bag.volumeMl} ml</div>
                </div>
                <div className="inv-actions">
                    <BloodGroupTag value={bag.bloodGroup} />
                    <BagStatusTag status={bag.currentStatus} label={bag.currentStatusLabel} />
                </div>
            </div>

            <dl className="inv-parent" style={{ gridTemplateColumns: 'repeat(3, 1fr)' }}>
                <div>
                    <dt>Vị trí lưu trữ</dt>
                    <dd>
                        {bag.storageLocation?.locationName ?? '—'}
                        {currentZone ? ` (${storageZoneMeta(currentZone).label})` : ''}
                    </dd>
                </div>
                <div><dt>Thu thập</dt><dd>{fmtDateTimeSec(bag.collectedAt)}</dd></div>
                <div><dt>Hết hạn</dt><dd style={bag.isExpired ? { color: 'var(--c-danger)' } : undefined}>{fmtDateTimeSec(bag.expiredAt)}</dd></div>
            </dl>

            {misplaced && (
                <Alert
                    type="error"
                    showIcon
                    icon={<WarningOutlined />}
                    title={
                        bag.currentStatus === 'LOCKED'
                            ? 'Cảnh báo: Túi đã tạm khóa nhưng chưa chuyển sang tủ Cách ly phù hợp'
                            : 'Cảnh báo: Túi máu đang nằm lệch phân vùng lưu trữ'
                    }
                    description={
                        <div style={{ display: 'flex', flexWrap: 'wrap', gap: 8, alignItems: 'center', marginTop: 4 }}>
                            <span>
                                Vị trí hiện tại thuộc phân vùng <b>{storageZoneMeta(currentZone).label}</b>, không khớp trạng thái{' '}
                                <b>{bag.currentStatusLabel}</b>. Vui lòng chuyển vật lý sang{' '}
                                <b>{storageZoneMeta(getRequiredZoneForBagStatus(bag.currentStatus)).label}</b>.
                            </span>
                            {canRelocateCurrent && (
                                <Can do={PERMISSIONS.INVENTORY_EDIT}>
                                    <Button size="small" danger icon={<SwapOutlined />} onClick={openRelocate}>
                                        Chuyển tủ ngay
                                    </Button>
                                </Can>
                            )}
                        </div>
                    }
                />
            )}

            {bag.isDiscarded && <Alert type="error" showIcon title="Túi máu đã bị tiêu hủy, không thể cập nhật trạng thái." />}
            {isProcessed && !bag.isDiscarded && (
                <Alert
                    type="info"
                    showIcon
                    title="Túi máu gốc đã được điều chế tách thành phần (PROCESSED)"
                    description="Đây là trạng thái kết thúc của túi mẹ và không thể chuyển trạng thái thủ công."
                />
            )}
            {bag.isLocked && !bag.isDiscarded && bag.canUnlock === false && bag.unlockBlockReason && (
                <Alert type="error" showIcon title="Không được phép mở khóa túi máu" description={bag.unlockBlockReason} />
            )}
            {bag.isLocked && !bag.isDiscarded && !misplaced && bag.canUnlock !== false && (
                <Alert type="warning" showIcon title="Túi máu đang bị tạm khóa." />
            )}
            {isIssued && !bag.isDiscarded && !bag.isExpired && (
                <Alert
                    type="info"
                    showIcon
                    title="Túi máu đang ở trạng thái Đã xuất kho"
                    description="Không thể chuyển thủ công sang Có sẵn hoặc Đã truyền tại kho. Việc xác nhận truyền máu tại giường hoặc lập phiếu hoàn trả phải thực hiện trên phân hệ Lâm sàng."
                />
            )}
            {bag.isExpired && !bag.isDiscarded && (
                <Alert
                    type="error"
                    showIcon
                    title="Túi máu đã hết hạn sử dụng: không thể cập nhật trạng thái. Vui lòng lập biên bản tiêu hủy."
                />
            )}

            <ol className="scan-steps" aria-label="Vòng đời túi máu">
                {bag.timeline.map((s) => {
                    const state = s.completed ? 'done' : s.step === bag.currentStep ? 'current' : 'todo'
                    return (
                        <li key={s.step} className={`scan-step is-${state}`}>
                            <span className="scan-step__dot">{s.completed ? <CheckCircleFilled /> : s.step === bag.currentStep ? <ClockCircleOutlined /> : s.step}</span>
                            <b>{s.name}</b>
                            <small>{s.completed ? fmtDateTimeSec(s.timestamp) : 'Chưa thực hiện'}</small>
                        </li>
                    )
                })}
            </ol>

            {nextHint && <Alert type="info" showIcon title={nextHint} />}

            <Can
                do={PERMISSIONS.INVENTORY_EDIT}
                fallback={<Alert type="warning" showIcon title="Bạn chỉ có quyền xem, không thể cập nhật trạng thái." />}
            >
                {!terminal && (
                    targets.length === 0 ? (
                        <Alert type="info" showIcon title="Không có trạng thái nào có thể cập nhật thủ công cho túi này." />
                    ) : (
                        <div className="scan-form">
                            <div className="stk-field">
                                <label>Chuyển sang trạng thái</label>
                                <Select
                                    value={target}
                                    onChange={(v) => { setTarget(v); setLocationId(undefined) }}
                                    options={options}
                                    style={{ width: '100%' }}
                                />
                            </div>
                            {needsLocation && targetRequiredZone && (
                                <div className="stk-field">
                                    <label>
                                        Vị trí lưu trữ ({storageZoneMeta(targetRequiredZone).label}){' '}
                                        {locationRequired ? <span className="stk-req">*</span> : '(tùy chọn)'}
                                    </label>
                                    <Select
                                        allowClear={!locationRequired}
                                        showSearch
                                        optionFilterProp="label"
                                        placeholder={
                                            locationRequired
                                                ? `Bắt buộc chọn tủ ${storageZoneMeta(targetRequiredZone).shortLabel} (${storageHint(componentCode, componentTypes)})`
                                                : 'Giữ nguyên vị trí hiện tại'
                                        }
                                        options={locOptions}
                                        value={locationId}
                                        onChange={setLocationId}
                                        notFoundContent={`Không có tủ ${storageZoneMeta(targetRequiredZone).shortLabel} phù hợp đang trống`}
                                        style={{ width: '100%' }}
                                    />
                                </div>
                            )}
                            <div className="stk-field scan-form__notes">
                                <label>
                                    Ghi chú {notesRequired ? <span className="stk-req">*</span> : ''}
                                </label>
                                <Input
                                    maxLength={255}
                                    value={notes}
                                    onChange={(e) => setNotes(e.target.value)}
                                    placeholder={notesRequired ? 'Bắt buộc nhập lý do mở khóa túi máu' : 'Không bắt buộc'}
                                />
                            </div>
                            <Button
                                type="primary"
                                size="large"
                                loading={transition.isPending}
                                disabled={!target || (locationRequired && !locationId) || (notesRequired && !notes.trim())}
                                onClick={submit}
                            >
                                Cập nhật trạng thái
                            </Button>
                        </div>
                    )
                )}
            </Can>

            <RelocateBagModal
                bag={relocating}
                onClose={() => setRelocating(null)}
                onRelocated={() => onChanged(bag.barcode)}
            />
        </SectionCard>
    )
}