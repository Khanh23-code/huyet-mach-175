import { useState } from 'react'
import { Alert } from 'antd'
import DonorHeader from './DonorHeader'
import SurveyPanel from './SurveyPanel'
import ClinicalForm from './ClinicalForm'
import { answersFrom, type Answers } from '../format'
import type { SurveyDetail } from '../types'

interface Props {
    detail: SurveyDetail
    /** Quyền nhập sinh hiệu & test nhanh (SCREENING_EDIT) */
    canEditVitals: boolean
    /** Quyền Bác sĩ kết luận đạt/tạm hoãn/không đạt (SCREENING_APPROVE) */
    canApprove: boolean
    onSaved: () => void
}

/** Render lại bằng key={appointmentId} ở nơi dùng để reset form khi đổi người hiến. */
export default function ScreeningWorkspace({ detail, canEditVitals, canApprove, onSaved }: Props) {
    const done = detail.clinical.screeningStatus !== 'PENDING'
    const editableVitals = (canEditVitals || canApprove) && !done
    const editableConclusion = canApprove && !done
    const hasServerAnswers = !!detail.survey.surveyAnswers
    // Khách vãng lai chưa có bảng hỏi: BE bắt buộc gửi kèm surveyAnswers khi Bác sĩ kết luận
    const enterAnswers = editableConclusion && !hasServerAnswers

    const [answers, setAnswers] = useState<Answers>(() => answersFrom(detail.survey.surveyAnswers))

    const shown: Answers | null = enterAnswers ? answers : hasServerAnswers ? answersFrom(detail.survey.surveyAnswers) : null

    const hasActiveDeferral = Boolean(
        !detail.donor.isPermanentlyDeferred &&
            detail.donor.deferredUntil &&
            new Date(detail.donor.deferredUntil) > new Date(),
    )

    return (
        <>
            <DonorHeader detail={detail} />

            {detail.donor.isPermanentlyDeferred && (
                <Alert
                    type="error"
                    showIcon
                    title="CẢNH BÁO: Người hiến thuộc diện CẤM HIẾN MÁU VĨNH VIỄN"
                    description={
                        detail.donor.permanentDeferralReason ||
                        'Không được phép kết luận Đạt tiêu chuẩn theo TT 26/2013/TT-BYT.'
                    }
                />
            )}

            {hasActiveDeferral && (
                <Alert
                    type="warning"
                    showIcon
                    title={`Người hiến đang trong thời gian tạm hoãn đến ngày ${detail.donor.deferredUntil}`}
                    description={detail.donor.permanentDeferralReason || 'Cân nhắc kết luận Tạm hoãn.'}
                />
            )}

            {editableConclusion && !detail.donor.isEligible84Days && (
                <Alert
                    type="warning"
                    showIcon
                    title="Người hiến chưa đủ 84 ngày kể từ lần hiến gần nhất"
                    description="Cân nhắc kết luận Tạm hoãn."
                />
            )}

            <div className="sc-grid">
                <SurveyPanel
                    survey={detail.survey}
                    answers={shown}
                    editable={enterAnswers}
                    onChange={(k, val) => setAnswers((p) => ({ ...p, [k]: val }))}
                />
                <ClinicalForm
                    detail={detail}
                    editableVitals={editableVitals}
                    editableConclusion={editableConclusion}
                    sendAnswers={enterAnswers}
                    answers={answers}
                    onSaved={onSaved}
                />
            </div>
        </>
    )
}