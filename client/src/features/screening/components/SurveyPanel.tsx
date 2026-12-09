import { Radio } from 'antd'
import { ExclamationCircleOutlined, FileTextOutlined } from '@ant-design/icons'
import { SectionCard, StatusPill } from '@/shared/components'
import { QUESTIONS, fmtDateTime, questionMeta, type Answers } from '../format'
import type { SurveyOnlineDetail } from '../types'

interface Props {
    survey: SurveyOnlineDetail
    /** Hiển thị đáp án (đọc từ BE hoặc đang nhập tại chỗ); null = chưa có */
    answers: Answers | null
    /** Khách vãng lai chưa có bảng hỏi: bác sĩ nhập tại chỗ */
    editable: boolean
    onChange: (key: string, value: boolean) => void
}

export default function SurveyPanel({ survey, answers, editable, onChange }: Props) {
    const keys = answers
        ? [...QUESTIONS.map((q) => q.key), ...Object.keys(answers).filter((k) => !QUESTIONS.some((q) => q.key === k))]
        : []

    const liveRisk = answers ? keys.filter((k) => questionMeta(k).risk && answers[k] === true).length : 0
    const unansweredCount = answers ? keys.filter((k) => answers[k] == null).length : 0
    const risk = editable ? liveRisk : survey.riskScore

    let badge = <StatusPill tone="neutral">Chưa khai bảng hỏi</StatusPill>
    if (editable) {
        badge =
            unansweredCount > 0 ? (
                <StatusPill tone="warning">
                    {liveRisk > 0 ? `Còn ${unansweredCount} câu • ${liveRisk} cảnh báo` : `Còn ${unansweredCount} câu chưa chọn`}
                </StatusPill>
            ) : liveRisk > 0 ? (
                <StatusPill tone="warning">Có {liveRisk} cảnh báo</StatusPill>
            ) : (
                <StatusPill tone="success">Đủ 9 câu • Không cảnh báo</StatusPill>
            )
    } else if (survey.hasSubmittedSurvey) {
        badge =
            risk > 0 || survey.hasRisk ? (
                <StatusPill tone="warning">Có {risk} cảnh báo</StatusPill>
            ) : (
                <StatusPill tone="success">Không có cảnh báo</StatusPill>
            )
    }

    return (
        <SectionCard>
            <div className="sc-panel-head">
                <span className="sc-icon"><FileTextOutlined /></span>
                <div className="sc-panel-title">
                    <b>Tóm tắt bảng hỏi online</b>
                    <small>
                        {editable
                            ? 'Người hiến chưa khai trước, hãy hỏi trực tiếp và chọn đầy đủ 9 câu'
                            : survey.hasSubmittedSurvey
                                ? `Hoàn thành lúc ${fmtDateTime(survey.surveySubmittedAt)}`
                                : 'Không có dữ liệu bảng hỏi'}
                    </small>
                </div>
                {badge}
            </div>

            {answers ? (
                <div className="sc-qa">
                    {keys.map((k) => {
                        const meta = questionMeta(k)
                        const val = answers[k]
                        const yes = val === true
                        const unanswered = val == null
                        return (
                            <div className="sc-qa-row" key={k}>
                                <span>{meta.label}</span>
                                {editable ? (
                                    <Radio.Group
                                        optionType="button"
                                        buttonStyle="solid"
                                        size="small"
                                        value={unanswered ? undefined : val}
                                        onChange={(e) => onChange(k, Boolean(e.target.value))}
                                        options={[
                                            { label: 'Có', value: true },
                                            { label: 'Không', value: false },
                                        ]}
                                    />
                                ) : (
                                    <b className={unanswered ? 'sc-muted' : yes && meta.risk ? 'sc-qa-risk' : 'sc-qa-ok'}>
                                        {unanswered ? 'Chưa trả lời' : yes ? 'Có' : 'Không'}
                                    </b>
                                )}
                            </div>
                        )
                    })}
                </div>
            ) : (
                <div className="sc-empty">Chưa có đáp án bảng hỏi</div>
            )}

            <div className="sc-note">
                <ExclamationCircleOutlined />
                <span>Kết quả bảng hỏi online chỉ để tham khảo, quyết định cuối cùng thuộc về nhân viên y tế.</span>
            </div>
        </SectionCard>
    )
}