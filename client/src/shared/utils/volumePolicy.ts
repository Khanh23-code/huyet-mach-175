export type AllocationVolumeSeverity =
    | 'Optimal'
    | 'PartialWarning'
    | 'ExcessWarning'
    | 'HighExcessWarning'
    | 'HardBlock'

export interface AllocationVolumeEvaluation {
    severity: AllocationVolumeSeverity
    requestedVolumeMl: number
    totalAllocatedVolumeMl: number
    deltaVolumeMl: number
    deviationPercent: number
    minFulfillmentRatio: number
    maxOptimalRatio: number
    requiresReason: boolean
    isHardBlocked: boolean
    canEmergencyOverride: boolean
    canConfirmWithinTolerance: boolean
    blockCode: 'REDUNDANT_BAG' | 'PEDIATRIC_BAG_OVERSIZE' | null
    message: string
}

export const MIN_REQUESTED_VOLUME_ML = 50
export const MAX_REQUESTED_VOLUME_ML = 5000
export const PEDIATRIC_REQUEST_THRESHOLD_ML = 150
export const PEDIATRIC_DISALLOWED_BAG_VOLUME_ML = 250

const STANDARD_MIN_RATIO = 0.9
const STANDARD_MAX_OPTIMAL_RATIO = 1.15
const PLATELET_MIN_RATIO = 0.85
const PLATELET_MAX_OPTIMAL_RATIO = 1.2
const HIGH_EXCESS_RATIO = 1.3
const HIGH_EXCESS_DELTA_ML = 150

export const VOLUME_PRESETS_BY_COMPONENT: Record<string, number[]> = {
    WB: [250, 350, 450, 700],
    PRBC: [250, 500, 750, 1000],
    FFP: [150, 200, 250, 500],
    PLT: [50, 150, 250],
}

export const DEFAULT_VOLUME_BY_COMPONENT: Record<string, number> = {
    WB: 350,
    PRBC: 250,
    FFP: 200,
    PLT: 150,
}

export const PARTIAL_VARIANCE_REASONS: string[] = [
    'Cấp đợt 1 - truyền trước từng đơn vị',
    'Kho hiện không đủ tồn thể tích yêu cầu',
    'Kho chỉ còn túi cỡ nhỏ hơn - sẽ bổ sung đợt sau',
]

export const EXCESS_VARIANCE_REASONS: string[] = [
    'Kho hết túi cỡ nhỏ hơn - đã trao đổi lâm sàng, xuất bàn giao từng túi',
    'Chênh lệch theo quy cách túi kín hiện có trong kho',
    'Bác sĩ xác nhận nhận túi cỡ lớn hơn theo tình trạng lâm sàng',
]

export function getPresetsForComponent(componentCode?: string | null): number[] {
    const key = (componentCode || '').toUpperCase()
    return VOLUME_PRESETS_BY_COMPONENT[key] ?? [250, 500, 750]
}

export function getDefaultVolumeForComponent(componentCode?: string | null): number {
    const key = (componentCode || '').toUpperCase()
    return DEFAULT_VOLUME_BY_COMPONENT[key] ?? 250
}

export function formatMl(volumeMl?: number | null): string {
    const value = Number.isFinite(volumeMl) ? Math.round(volumeMl ?? 0) : 0
    return `${value.toLocaleString('vi-VN')} ml`
}

export function formatVolumeWithUnits(volumeMl?: number | null, units?: number | null): string {
    const mlText = formatMl(volumeMl)
    if (units != null && units > 0) {
        return `${mlText} (${units} túi)`
    }
    return mlText
}

export function evaluateAllocationVolume(
    requestedVolumeMl: number,
    existingAllocatedVolumeMl: number,
    newlySelectedBagVolumes: number[],
    componentCode?: string | null,
    urgencyLevel?: string | null,
): AllocationVolumeEvaluation {
    const addedVolumeMl = newlySelectedBagVolumes.reduce((sum, v) => sum + v, 0)
    const totalAllocatedVolumeMl = existingAllocatedVolumeMl + addedVolumeMl
    const deltaVolumeMl = totalAllocatedVolumeMl - requestedVolumeMl
    const ratio = requestedVolumeMl > 0 ? totalAllocatedVolumeMl / requestedVolumeMl : 1
    const deviationPercent = Math.round((ratio - 1) * 1000) / 10

    const isPlatelet = (componentCode || '').toUpperCase() === 'PLT'
    const minRatio = isPlatelet ? PLATELET_MIN_RATIO : STANDARD_MIN_RATIO
    const maxOptimalRatio = isPlatelet ? PLATELET_MAX_OPTIMAL_RATIO : STANDARD_MAX_OPTIMAL_RATIO
    const canEmergencyOverride = urgencyLevel === 'EMERGENCY'

    // Tầng 1a — Chặn chọn dư nguyên 1 túi vô ích
    if (newlySelectedBagVolumes.length > 0 && totalAllocatedVolumeMl > requestedVolumeMl) {
        const smallestNewBag = Math.min(...newlySelectedBagVolumes)
        if (totalAllocatedVolumeMl - smallestNewBag >= requestedVolumeMl) {
            return {
                severity: 'HardBlock',
                requestedVolumeMl,
                totalAllocatedVolumeMl,
                deltaVolumeMl,
                deviationPercent,
                minFulfillmentRatio: minRatio,
                maxOptimalRatio,
                requiresReason: true,
                isHardBlocked: true,
                canEmergencyOverride,
                canConfirmWithinTolerance: false,
                blockCode: 'REDUNDANT_BAG',
                message: `Tập túi đang chọn (${totalAllocatedVolumeMl} ml) bị dư ít nhất 1 túi không cần thiết so với yêu cầu ${requestedVolumeMl} ml (bỏ bớt túi ${smallestNewBag} ml vẫn còn ${totalAllocatedVolumeMl - smallestNewBag} ml ≥ ${requestedVolumeMl} ml). Vui lòng bỏ bớt túi thừa.`,
            }
        }
    }

    // Tầng 1b — Chặn lệch cỡ túi nguy hiểm cho yêu cầu nhỏ (Nhi khoa <= 150 ml chọn túi >= 250 ml)
    if (
        requestedVolumeMl <= PEDIATRIC_REQUEST_THRESHOLD_ML &&
        newlySelectedBagVolumes.some((v) => v >= PEDIATRIC_DISALLOWED_BAG_VOLUME_ML)
    ) {
        const largestBag = Math.max(...newlySelectedBagVolumes)
        return {
            severity: 'HardBlock',
            requestedVolumeMl,
            totalAllocatedVolumeMl,
            deltaVolumeMl,
            deviationPercent,
            minFulfillmentRatio: minRatio,
            maxOptimalRatio,
            requiresReason: true,
            isHardBlocked: true,
            canEmergencyOverride,
            canConfirmWithinTolerance: false,
            blockCode: 'PEDIATRIC_BAG_OVERSIZE',
            message: `Yêu cầu thể tích nhỏ (${requestedVolumeMl} ml - nghi ngờ đối tượng nhi khoa) không được chọn túi cỡ người lớn (${largestBag} ml ≥ ${PEDIATRIC_DISALLOWED_BAG_VOLUME_ML} ml) để phòng quá tải tuần hoàn (TACO). Vui lòng chọn túi thể tích nhỏ hơn.`,
        }
    }

    // Tầng 2a — Thừa ngoài biên độ chuẩn
    if (ratio > maxOptimalRatio) {
        const isHighExcess = ratio >= HIGH_EXCESS_RATIO || deltaVolumeMl >= HIGH_EXCESS_DELTA_ML
        return {
            severity: isHighExcess ? 'HighExcessWarning' : 'ExcessWarning',
            requestedVolumeMl,
            totalAllocatedVolumeMl,
            deltaVolumeMl,
            deviationPercent,
            minFulfillmentRatio: minRatio,
            maxOptimalRatio,
            requiresReason: true,
            isHardBlocked: false,
            canEmergencyOverride: false,
            canConfirmWithinTolerance: false,
            blockCode: null,
            message: isHighExcess
                ? `Tổng thể tích chọn (${totalAllocatedVolumeMl} ml) vượt +${deltaVolumeMl} ml (+${deviationPercent}%) so với yêu cầu ${requestedVolumeMl} ml. Khuyến nghị: ưu tiên túi cỡ nhỏ hơn nếu kho có, hoặc giữ/xuất trước 1 túi và giữ túi còn lại tại tủ kho để tránh lãng phí và quá tải tuần hoàn (TACO).`
                : `Tổng thể tích chọn (${totalAllocatedVolumeMl} ml) vượt +${deltaVolumeMl} ml (+${deviationPercent}%) so với yêu cầu ${requestedVolumeMl} ml. Vui lòng chọn hoặc nhập lý do xác nhận.`,
        }
    }

    // Tầng 2b — Giữ chỗ từng phần / thiếu
    if (ratio < minRatio) {
        const missingMl = requestedVolumeMl - totalAllocatedVolumeMl
        return {
            severity: 'PartialWarning',
            requestedVolumeMl,
            totalAllocatedVolumeMl,
            deltaVolumeMl,
            deviationPercent,
            minFulfillmentRatio: minRatio,
            maxOptimalRatio,
            requiresReason: true,
            isHardBlocked: false,
            canEmergencyOverride: false,
            canConfirmWithinTolerance: false,
            blockCode: null,
            message: `Giữ chỗ từng phần (${totalAllocatedVolumeMl} / ${requestedVolumeMl} ml, còn thiếu ${missingMl} ml). Phiếu giữ trạng thái PENDING để bổ sung sau.`,
        }
    }

    // Đạt chuẩn (90%–115%, riêng PLT 85%–120%)
    const canConfirmWithinTolerance = totalAllocatedVolumeMl < requestedVolumeMl
    const optimalMessage =
        deltaVolumeMl === 0
            ? `Khớp chính xác 100% thể tích yêu cầu (${totalAllocatedVolumeMl} ml).`
            : deltaVolumeMl > 0
              ? `Đạt chuẩn theo quy cách túi kín (+${deltaVolumeMl} ml / +${deviationPercent}%).`
              : `Trong biên độ chấp nhận theo quy cách túi kín (${totalAllocatedVolumeMl} / ${requestedVolumeMl} ml, lệch ${deltaVolumeMl} ml). Có thể chốt đủ hoặc giữ bổ sung thêm.`

    return {
        severity: 'Optimal',
        requestedVolumeMl,
        totalAllocatedVolumeMl,
        deltaVolumeMl,
        deviationPercent,
        minFulfillmentRatio: minRatio,
        maxOptimalRatio,
        requiresReason: false,
        isHardBlocked: false,
        canEmergencyOverride: false,
        canConfirmWithinTolerance,
        blockCode: null,
        message: optimalMessage,
    }
}
