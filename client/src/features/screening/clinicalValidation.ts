import { QUESTIONS, type Answers } from './format'
import type {
    AboGroup,
    Conclusion,
    RhValue,
    SurveyClinicalDetail,
    SurveyDonorSummary,
    TargetVolume,
    UpdateClinicalRequest,
} from './types'

/** Giá trị form để dạng chuỗi, chuyển sang số khi gửi. */
export interface ClinicalFormValues {
    weightKg: string
    systolic: string
    diastolic: string
    pulse: string
    hemoglobin: string
    bodyTemp: string
    hbsag: '' | 'NEG' | 'POS'
    preliminaryBloodType: string
    targetVolume: '' | TargetVolume
    bloodType: '' | AboGroup
    rhFactor: '' | RhValue
    notes: string
    deferralReason: string
    deferralUntil: string
}

export type FormErrors = Partial<Record<keyof ClinicalFormValues | '_form', string>>

type NumField = 'weightKg' | 'systolic' | 'diastolic' | 'pulse' | 'hemoglobin' | 'bodyTemp'

export const ABO_OPTIONS = (['A', 'B', 'AB', 'O'] as const).map((v) => ({ value: v, label: v }))
export const RH_OPTIONS = [
    { value: 'POSITIVE', label: 'Rh+ (dương)' },
    { value: 'NEGATIVE', label: 'Rh- (âm)' },
]

// Khoảng hợp lệ lấy từ UpdateClinicalScreeningRequest ở BE
const NUMERIC: { key: NumField; label: string; min: number; max: number; unit: string }[] = [
    { key: 'weightKg', label: 'Cân nặng', min: 30, max: 250, unit: 'kg' },
    { key: 'systolic', label: 'Huyết áp tâm thu', min: 50, max: 250, unit: 'mmHg' },
    { key: 'diastolic', label: 'Huyết áp tâm trương', min: 30, max: 150, unit: 'mmHg' },
    { key: 'pulse', label: 'Mạch', min: 30, max: 200, unit: 'lần/phút' },
    { key: 'hemoglobin', label: 'Hemoglobin', min: 50, max: 250, unit: 'g/L' },
    { key: 'bodyTemp', label: 'Thân nhiệt', min: 34, max: 42, unit: '°C' },
]

const VOLUME_ML_MAP: Record<TargetVolume, number> = {
    VOL_250: 250,
    VOL_350: 350,
    VOL_450: 450,
}

const isFemaleGender = (gender?: string | null): boolean => {
    if (!gender) return false
    const g = gender.trim().toLowerCase()
    return g === 'nữ' || g === 'nu' || g === 'female' || g === 'f'
}

export const emptyValues = (): ClinicalFormValues => ({
    weightKg: '',
    systolic: '',
    diastolic: '',
    pulse: '',
    hemoglobin: '',
    bodyTemp: '',
    hbsag: '',
    preliminaryBloodType: '',
    targetVolume: '',
    bloodType: '',
    rhFactor: '',
    notes: '',
    deferralReason: '',
    deferralUntil: '',
})

const isAbo = (v?: string | null): v is AboGroup => v === 'A' || v === 'B' || v === 'AB' || v === 'O'

/** donor.rhFactor từ BE là "Rh+" | "Rh-" */
const rhFromDonor = (rh?: string | null): '' | RhValue =>
    rh === 'Rh+' ? 'POSITIVE' : rh === 'Rh-' ? 'NEGATIVE' : ''

export const valuesFromClinical = (
    c: SurveyClinicalDetail,
    donor?: Pick<SurveyDonorSummary, 'bloodType' | 'rhFactor'>,
): ClinicalFormValues => ({
    weightKg: c.weightKg != null ? String(c.weightKg) : '',
    systolic: c.systolicBloodPressure != null ? String(c.systolicBloodPressure) : '',
    diastolic: c.diastolicBloodPressure != null ? String(c.diastolicBloodPressure) : '',
    pulse: c.pulse != null ? String(c.pulse) : '',
    hemoglobin: c.hemoglobinLevel != null ? String(c.hemoglobinLevel) : '',
    bodyTemp: c.bodyTemp != null ? String(c.bodyTemp) : '',
    hbsag: c.rapidHbsAgNegative == null ? '' : c.rapidHbsAgNegative ? 'NEG' : 'POS',
    preliminaryBloodType: c.preliminaryBloodType ?? '',
    targetVolume: c.targetVolumeMl ?? '',
    bloodType: isAbo(donor?.bloodType) ? donor.bloodType : '',
    rhFactor: rhFromDonor(donor?.rhFactor),
    notes: c.clinicalNotes ?? '',
    deferralReason: c.deferralReason ?? '',
    deferralUntil: c.deferralUntil ?? '',
})

const toNumber = (s: string) => Number(s.trim().replace(',', '.'))

export type ValidationResult =
    | { ok: true; payload: UpdateClinicalRequest }
    | { ok: false; errors: FormErrors }

export function validateClinical(
    v: ClinicalFormValues,
    status: Conclusion,
    ctx: { sendAnswers: boolean; answers: Answers; gender?: string | null; requireRapidHbsAg?: boolean },
): ValidationResult {
    const errors: FormErrors = {}
    const nums: Partial<Record<NumField, number>> = {}
    const qualified = status === 'QUALIFIED'

    if (ctx.sendAnswers) {
        const missing = QUESTIONS.some((q) => typeof ctx.answers[q.key] !== 'boolean')
        if (missing) {
            errors._form = 'Vui lòng hỏi và chọn đầy đủ Đáp án (Có/Không) cho tất cả 9 câu hỏi khảo sát sức khỏe.'
        }
    }

    for (const f of NUMERIC) {
        const raw = v[f.key].trim()
        if (raw === '') {
            if (qualified) errors[f.key] = `Vui lòng nhập ${f.label.toLowerCase()}`
            continue
        }
        const n = toNumber(raw)
        if (Number.isNaN(n)) errors[f.key] = `${f.label} không hợp lệ`
        else if (n < f.min || n > f.max) errors[f.key] = `${f.label} phải từ ${f.min} đến ${f.max} ${f.unit}`
        else nums[f.key] = n
    }

    if (qualified) {
        if (!errors._form) {
            if (ctx.answers.q7_infectious_risk === true) {
                errors._form = 'Câu 7 (nguy cơ lây nhiễm HIV/Viêm gan B/C) là "Có" — không thể kết luận Đạt tiêu chuẩn.'
            } else if (ctx.answers.q9_female_specific === true) {
                errors._form = 'Câu 9 (mang thai / nuôi con nhỏ / kỳ kinh nguyệt) là "Có" — không thể kết luận Đạt tiêu chuẩn.'
            }
        }

        const isFemale = isFemaleGender(ctx.gender)
        const minWeight = isFemale ? 42 : 45
        if (nums.weightKg != null && nums.weightKg < minWeight) {
            errors.weightKg = `Cân nặng tối thiểu đối với ${isFemale ? 'nữ' : 'nam'} là ${minWeight} kg`
        }

        if (nums.pulse != null && (nums.pulse < 60 || nums.pulse > 90)) {
            errors.pulse = 'Mạch phải nằm trong khoảng 60 - 90 lần/phút'
        }

        if (nums.systolic != null && (nums.systolic < 100 || nums.systolic > 140)) {
            errors.systolic = 'Huyết áp tâm thu phải từ 100 đến 140 mmHg'
        }

        if (nums.diastolic != null && (nums.diastolic < 60 || nums.diastolic > 90)) {
            errors.diastolic = 'Huyết áp tâm trương phải từ 60 đến 90 mmHg'
        }

        if (nums.systolic != null && nums.diastolic != null && nums.systolic <= nums.diastolic && !errors.systolic) {
            errors.systolic = 'Huyết áp tâm thu phải lớn hơn huyết áp tâm trương'
        }

        if (nums.bodyTemp != null && nums.bodyTemp > 37.5) {
            errors.bodyTemp = 'Thân nhiệt phải ≤ 37.5°C để đạt tiêu chuẩn hiến máu'
        }

        if (v.hbsag === 'POS') {
            errors.hbsag = 'HBsAg dương tính, không thể kết luận Đạt tiêu chuẩn'
        } else if ((ctx.requireRapidHbsAg ?? true) && v.hbsag === '') {
            errors.hbsag = 'Đợt hiến này bắt buộc chọn kết quả test nhanh HBsAg'
        }

        if (v.targetVolume === '') errors.targetVolume = 'Vui lòng chọn thể tích máu chỉ định'
        if (v.bloodType === '') errors.bloodType = 'Vui lòng chọn nhóm máu ABO'
        if (v.rhFactor === '') errors.rhFactor = 'Vui lòng chọn yếu tố Rh'

        const targetMl = v.targetVolume ? VOLUME_ML_MAP[v.targetVolume] : undefined
        if (targetMl != null && nums.weightKg != null && targetMl > nums.weightKg * 9 && !errors.targetVolume) {
            errors.targetVolume = `Thể tích vượt quá giới hạn ≤ 9 ml/kg (tối đa ${Math.floor(nums.weightKg * 9)} ml)`
        }

        if (nums.hemoglobin != null) {
            if (nums.hemoglobin < 120) {
                errors.hemoglobin = 'Hemoglobin phải ≥ 120 g/L để đạt tiêu chuẩn'
            } else if (targetMl != null && targetMl >= 350 && nums.hemoglobin < 125) {
                errors.hemoglobin = `Hemoglobin phải ≥ 125 g/L khi chỉ định lấy ${targetMl} ml`
            }
        }
    } else if (v.deferralReason.trim() === '') {
        errors.deferralReason = 'Vui lòng nhập lý do tạm hoãn / không đạt'
    }

    if (v.notes.length > 500) errors.notes = 'Ghi chú tối đa 500 ký tự'
    if (v.deferralReason.length > 500) errors.deferralReason = 'Lý do tối đa 500 ký tự'

    if (Object.keys(errors).length > 0) return { ok: false, errors }

    const payload: UpdateClinicalRequest = {
        screeningStatus: status,
        weightKg: nums.weightKg,
        systolicBloodPressure: nums.systolic,
        diastolicBloodPressure: nums.diastolic,
        pulse: nums.pulse,
        hemoglobinLevel: nums.hemoglobin,
        bodyTemp: nums.bodyTemp,
        rapidHbsAgNegative: v.hbsag === '' ? undefined : v.hbsag === 'NEG',
        preliminaryBloodType: v.preliminaryBloodType.trim() || undefined,
        clinicalNotes: v.notes.trim() || undefined,
    }
    if (qualified) {
        payload.targetVolumeMl = v.targetVolume as TargetVolume
        payload.bloodType = v.bloodType as AboGroup
        payload.rhFactor = v.rhFactor as RhValue
    } else {
        payload.deferralReason = v.deferralReason.trim()
        if (status === 'DEFERRED' && v.deferralUntil.trim()) {
            payload.deferralUntil = v.deferralUntil.trim()
        }
    }
    if (ctx.sendAnswers) {
        const cleanAnswers: Record<string, boolean> = {}
        for (const q of QUESTIONS) {
            cleanAnswers[q.key] = Boolean(ctx.answers[q.key])
        }
        payload.surveyAnswers = cleanAnswers
    }

    return { ok: true, payload }
}