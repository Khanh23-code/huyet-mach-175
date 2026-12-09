import type { StatusPillTone } from '@/shared/components'
import type { Conclusion, ScreeningStatus } from './types'
export { formatDateTimeMedical, fmtDateTime, addDaysDateOnly, addDaysIso } from '@/shared/formatters/date'
export { formatBloodGroup, fmtBlood } from '@/shared/formatters/medical'

export const SCREENING_META: Record<ScreeningStatus, { label: string; color: string; tone: StatusPillTone }> = {
    PENDING: { label: 'Chờ khám', color: 'blue', tone: 'info' },
    QUALIFIED: { label: 'Đạt tiêu chuẩn', color: 'green', tone: 'success' },
    DEFERRED: { label: 'Tạm hoãn', color: 'orange', tone: 'warning' },
    UNQUALIFIED: { label: 'Không đạt', color: 'red', tone: 'danger' },
}

export const CONCLUSIONS: Conclusion[] = ['QUALIFIED', 'DEFERRED', 'UNQUALIFIED']

export const VOLUME_OPTIONS = [
    { value: 'VOL_250', label: '250 ml' },
    { value: 'VOL_350', label: '350 ml' },
    { value: 'VOL_450', label: '450 ml' },
]

/**
 * 9 câu của bảng hỏi online (khóa khớp BE: SurveysController / DbInitializer).
 * q1 chỉ là thông tin (đã từng hiến máu), q2..q9 trả lời "Có" sẽ tính là cảnh báo.
 * TODO: BE chưa trả nội dung câu hỏi. Đối chiếu nhãn dưới đây với bảng hỏi trên app người hiến.
 */
export const QUESTIONS: { key: string; label: string; risk: boolean }[] = [
    { key: 'q1_previous_donation', label: 'Anh/chị đã từng hiến máu chưa?', risk: false },
    { key: 'q2_chronic_diseases', label: 'Anh/chị từng mắc các bệnh mãn tính hoặc nặng (Tim mạch, huyết áp, tiểu đường, ung thư, gan, thận, máu...)?', risk: true },
    { key: 'q3_last_12_months', label: 'Trong 12 tháng gần đây: Có mắc sốt rét, giang mai, lao, phẫu thuật, được truyền máu, hoặc tiêm vắc-xin phòng dại?', risk: true },
    { key: 'q4_last_6_months', label: 'Trong 06 tháng gần đây: Có xăm mình, bấm lỗ tai/mũi, châm cứu, nội soi, tiếp xúc máu người khác, hoặc sống chung với người bị viêm gan B?', risk: true },
    { key: 'q5_last_14_days', label: 'Trong 14 ngày gần đây: Có bị cảm cúm, sốt, ho, đau họng, tiêu chảy, hoặc mới khỏi bệnh?', risk: true },
    { key: 'q6_last_7_days', label: 'Trong 07 ngày gần đây: Có dùng thuốc kháng sinh, thuốc kháng viêm, Aspirin, Corticoid hoặc tiêm vắc-xin?', risk: true },
    { key: 'q7_infectious_risk', label: 'Anh/chị có xét nghiệm HIV, Viêm gan B/C dương tính hoặc có hành vi quan hệ tình dục không an toàn, tiêm chích ma túy?', risk: true },
    { key: 'q8_unexplained_symptoms', label: 'Gần đây có bị sụt cân nhanh không rõ nguyên nhân, nổi hạch kéo dài, xuất huyết bất thường?', risk: true },
    { key: 'q9_female_specific', label: '(Dành riêng cho Nữ) Hiện có đang mang thai, nuôi con dưới 12 tháng tuổi, hoặc đang trong kỳ kinh nguyệt?', risk: true },
]

export type AnswerValue = boolean | null
export type Answers = Record<string, AnswerValue>

export const toBool = (v: unknown) =>
    v === true || (typeof v === 'string' && v.toLowerCase() === 'true')

export const toAnswer = (v: unknown): AnswerValue => {
    if (v === true || (typeof v === 'string' && v.toLowerCase() === 'true')) return true
    if (v === false || (typeof v === 'string' && v.toLowerCase() === 'false')) return false
    return null
}

export const answersFrom = (raw?: Record<string, unknown> | null): Answers => {
    const out: Answers = Object.fromEntries(QUESTIONS.map((q) => [q.key, null]))
    if (raw) {
        for (const [k, v] of Object.entries(raw)) {
            out[k] = toAnswer(v)
        }
    }
    return out
}

export const questionMeta = (key: string) =>
    QUESTIONS.find((q) => q.key === key) ?? { key, label: key, risk: true }