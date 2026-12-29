import type { AboType, IndicatorKey, RhValue, TestResultValue } from './labTestsTypes'

export interface IndicatorMeta {
    key: IndicatorKey
    label: string
    hint: string
    group: 'SEROLOGY' | 'ANTIBODY' | 'NAT'
}

export const INDICATORS: IndicatorMeta[] = [
    { key: 'hivResult', label: 'HIV (Huyết thanh)', hint: 'Kháng nguyên / kháng thể HIV 1/2', group: 'SEROLOGY' },
    { key: 'hbvResult', label: 'Viêm gan B (HBsAg)', hint: 'Kháng nguyên bề mặt virus viêm gan B', group: 'SEROLOGY' },
    { key: 'hcvResult', label: 'Viêm gan C (Anti-HCV)', hint: 'Kháng thể virus viêm gan C', group: 'SEROLOGY' },
    { key: 'syphilisResult', label: 'Giang mai', hint: 'Sàng lọc Treponema pallidum', group: 'SEROLOGY' },
    { key: 'malariaResult', label: 'Sốt rét', hint: 'Ký sinh trùng sốt rét (tác nhân thứ 5)', group: 'SEROLOGY' },
    { key: 'irregularAntibody', label: 'Kháng thể bất thường', hint: 'Sàng lọc kháng thể bất thường hệ hồng cầu', group: 'ANTIBODY' },
    { key: 'natHiv', label: 'NAT - HIV', hint: 'Khuếch đại axit nucleic HIV', group: 'NAT' },
    { key: 'natHbv', label: 'NAT - HBV', hint: 'Khuếch đại axit nucleic HBV', group: 'NAT' },
    { key: 'natHcv', label: 'NAT - HCV', hint: 'Khuếch đại axit nucleic HCV', group: 'NAT' },
]

export const RESULT_OPTIONS: { label: string; value: TestResultValue }[] = [
    { label: 'Âm tính', value: 'NEGATIVE' },
    { label: 'Vùng xám', value: 'GRAYZONE' },
    { label: 'Dương tính', value: 'POSITIVE' },
]

export const WEAK_D_OPTIONS: { label: string; value: TestResultValue }[] = [
    { label: 'Âm tính (Rh âm)', value: 'NEGATIVE' },
    { label: 'Vùng xám', value: 'GRAYZONE' },
    { label: 'Dương tính (Xếp Rh+)', value: 'POSITIVE' },
]

export const ABO_OPTIONS: { value: AboType; label: string }[] = [
    { value: 'A', label: 'Nhóm A' },
    { value: 'B', label: 'Nhóm B' },
    { value: 'AB', label: 'Nhóm AB' },
    { value: 'O', label: 'Nhóm O' },
]

export const RH_OPTIONS: { value: RhValue; label: string }[] = [
    { value: 'POSITIVE', label: 'Rh dương (+)' },
    { value: 'NEGATIVE', label: 'Rh âm (-)' },
]

export const formatGroup = (abo: AboType, rh: RhValue) => `${abo}${rh === 'POSITIVE' ? '+' : '-'}`

export const formatTestResultLabel = (value?: string | null) => {
    switch (value) {
        case 'NEGATIVE':
            return 'Âm tính'
        case 'POSITIVE':
            return 'Dương tính'
        case 'GRAYZONE':
            return 'Vùng xám'
        default:
            return '—'
    }
}

export const formatConclusionLabel = (value?: string | null) => {
    switch (value) {
        case 'PASSED':
            return 'Đạt chuẩn'
        case 'FAILED':
            return 'Không đạt (Dương tính)'
        case 'INCONCLUSIVE':
            return 'Chưa xác định (Vùng xám)'
        default:
            return '—'
    }
}
