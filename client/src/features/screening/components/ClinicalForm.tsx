import { useState, type ReactNode } from 'react'
import { Alert, App, Button, DatePicker, Input, Radio, Select } from 'antd'
import { CheckOutlined, HeartOutlined, SaveOutlined } from '@ant-design/icons'
import dayjs from 'dayjs'
import { parseApiError } from '@/services/apiError'
import { SectionCard } from '@/shared/components'
import { BLOOD_GROUPS_DISPLAY } from '@/shared/constants/medical'
import { useSaveClinical, useSaveRapidTest } from '../hooks'
import {
    ABO_OPTIONS,
    RH_OPTIONS,
    validateClinical,
    valuesFromClinical,
    type ClinicalFormValues,
    type FormErrors,
} from '../clinicalValidation'
import { SCREENING_META, VOLUME_OPTIONS, fmtDateTime, type Answers } from '../format'
import type { Conclusion, SurveyDetail, UpdateClinicalRequest, UpdateRapidTestRequest } from '../types'

interface Props {
    detail: SurveyDetail
    /** Quyền nhập sinh hiệu & test nhanh (SCREENING_EDIT) */
    editableVitals: boolean
    /** Quyền Bác sĩ kết luận (SCREENING_APPROVE) */
    editableConclusion: boolean
    /** Gửi kèm đáp án bảng hỏi (khách vãng lai chưa có bảng hỏi) */
    sendAnswers: boolean
    answers: Answers
    onSaved: () => void
}

function Field({
    label,
    required,
    error,
    children,
}: {
    label: string
    required?: boolean
    error?: string
    children: ReactNode
}) {
    return (
        <div className="sc-field">
            <label>
                {label}
                {required && <span className="sc-req"> *</span>}
            </label>
            {children}
            {error && <div className="sc-err">{error}</div>}
        </div>
    )
}

const parseOptionalNum = (raw: string): number | undefined => {
    const t = raw.trim()
    if (!t) return undefined
    const n = Number(t.replace(',', '.'))
    return Number.isNaN(n) ? undefined : n
}

export default function ClinicalForm({
    detail,
    editableVitals,
    editableConclusion,
    sendAnswers,
    answers,
    onSaved,
}: Props) {
    const { message, modal } = App.useApp()
    const save = useSaveClinical()
    const saveRapidTest = useSaveRapidTest()
    const [v, setV] = useState<ClinicalFormValues>(() => valuesFromClinical(detail.clinical, detail.donor))
    const [errors, setErrors] = useState<FormErrors>({})
    const [pending, setPending] = useState<Conclusion | null>(null)

    const requireRapidHbsAg = detail.requireRapidHbsAg ?? true

    const set = <K extends keyof ClinicalFormValues>(key: K, value: ClinicalFormValues[K]) => {
        setV((p) => ({ ...p, [key]: value }))
        setErrors((p) => ({ ...p, [key]: undefined }))
    }

    const num = (key: 'weightKg' | 'systolic' | 'diastolic' | 'pulse' | 'hemoglobin' | 'bodyTemp', unit: string) => (
        <Input
            size="large"
            inputMode="decimal"
            suffix={unit}
            value={v[key]}
            disabled={!editableVitals}
            status={errors[key] ? 'error' : undefined}
            onChange={(e) => set(key, e.target.value.replace(/[^\d.,]/g, ''))}
        />
    )

    const handleSaveRapidTest = async () => {
        const body: UpdateRapidTestRequest = {
            weightKg: parseOptionalNum(v.weightKg),
            systolicBloodPressure: parseOptionalNum(v.systolic),
            diastolicBloodPressure: parseOptionalNum(v.diastolic),
            pulse: parseOptionalNum(v.pulse),
            hemoglobinLevel: parseOptionalNum(v.hemoglobin),
            bodyTemp: parseOptionalNum(v.bodyTemp),
            rapidHbsAgNegative: v.hbsag === '' ? undefined : v.hbsag === 'NEG',
            preliminaryBloodType: v.preliminaryBloodType.trim() || undefined,
            clinicalNotes: v.notes.trim() || undefined,
        }
        try {
            await saveRapidTest.mutateAsync({ appointmentId: detail.appointmentId, body })
            message.success('Đã lưu sinh hiệu & kết quả test nhanh (chờ Bác sĩ kết luận).')
        } catch (e) {
            message.error(parseApiError(e).message)
        }
    }

    const doSave = async (status: Conclusion, body: UpdateClinicalRequest) => {
        setPending(status)
        try {
            const r = await save.mutateAsync({ appointmentId: detail.appointmentId, body })
            message.success(r.message)
            onSaved()
        } catch (e) {
            message.error(parseApiError(e).message)
        } finally {
            setPending(null)
        }
    }

    const submit = (status: Conclusion) => {
        const res = validateClinical(v, status, {
            sendAnswers,
            answers,
            gender: detail.donor.gender,
            requireRapidHbsAg,
        })
        if (!res.ok) {
            setErrors(res.errors)
            message.error(res.errors._form ?? 'Vui lòng kiểm tra lại các trường được đánh dấu')
            return
        }
        setErrors({})
        const extraNotice =
            status === 'UNQUALIFIED' || v.hbsag === 'POS'
                ? ' Hồ sơ người hiến sẽ tự động gắn cờ Cấm hiến máu vĩnh viễn theo TT 26/2013/TT-BYT.'
                : status === 'DEFERRED' && v.deferralUntil
                  ? ` Người hiến sẽ bị tạm hoãn đến ngày ${dayjs(v.deferralUntil).format('DD/MM/YYYY')}.`
                  : ''
        modal.confirm({
            title: `Kết luận "${SCREENING_META[status].label}"?`,
            content: `Lưu kết quả sàng lọc cho ${detail.donor.fullName}. ${
                status === 'QUALIFIED'
                    ? 'Người hiến sẽ được chuyển sang phòng lấy máu.'
                    : `Hồ sơ sẽ đóng, không tạo phiên lấy máu.${extraNotice}`
            }`,
            okText: 'Xác nhận',
            cancelText: 'Kiểm tra lại',
            onOk: () => doSave(status, res.payload),
        })
    }

    const c = detail.clinical
    const meta = SCREENING_META[c.screeningStatus]

    return (
        <>
            <SectionCard>
                <div className="sc-actions" style={{ marginBottom: 16 }}>
                    {editableVitals && (
                        <Button
                            icon={<SaveOutlined />}
                            loading={saveRapidTest.isPending}
                            disabled={save.isPending}
                            onClick={() => void handleSaveRapidTest()}
                        >
                            Lưu sinh hiệu &amp; Test nhanh
                        </Button>
                    )}
                </div>

                <div className="sc-panel-head">
                    <span className="sc-icon"><HeartOutlined /></span>
                    <div className="sc-panel-title">
                        <b>Sinh hiệu &amp; Test nhanh sàng lọc</b>
                        <small>
                            {c.rapidTestedAt
                                ? `Đã nhập test nhanh bởi ${c.rapidTestTechnicianName || 'Nhân viên'} lúc ${fmtDateTime(c.rapidTestedAt)}`
                                : editableVitals
                                  ? 'Nhập kết quả đo sinh hiệu & test nhanh'
                                  : 'Kết quả đã ghi nhận'}
                        </small>
                    </div>
                </div>

                <div className="sc-form-grid">
                    <Field label="Huyết áp tâm thu" required error={errors.systolic}>{num('systolic', 'mmHg')}</Field>
                    <Field label="Huyết áp tâm trương" required error={errors.diastolic}>{num('diastolic', 'mmHg')}</Field>
                    <Field label="Mạch" required error={errors.pulse}>{num('pulse', 'lần/phút')}</Field>
                    <Field label="Thân nhiệt" required error={errors.bodyTemp}>{num('bodyTemp', '°C')}</Field>
                    <Field label="Cân nặng" required error={errors.weightKg}>{num('weightKg', 'kg')}</Field>
                    <Field label="Hemoglobin" required error={errors.hemoglobin}>{num('hemoglobin', 'g/L')}</Field>
                </div>

                <Field label="Test nhanh HBsAg" required={requireRapidHbsAg} error={errors.hbsag}>
                    <Radio.Group
                        optionType="button"
                        buttonStyle="solid"
                        disabled={!editableVitals}
                        value={v.hbsag || undefined}
                        onChange={(e) => set('hbsag', e.target.value)}
                        options={[
                            { label: 'Âm tính', value: 'NEG' },
                            { label: 'Dương tính', value: 'POS' },
                        ]}
                    />
                </Field>

                {v.hbsag === 'POS' && (
                    <Alert
                        type="error"
                        showIcon
                        style={{ marginBottom: 14 }}
                        title="Cảnh báo HBsAg dương tính"
                        description="Theo Thông tư 26/2013/TT-BYT, người hiến có kết quả test nhanh HBsAg dương tính sẽ tự động bị gắn cờ Cấm hiến máu vĩnh viễn trên hồ sơ."
                    />
                )}

                <Field label="Nhóm máu sơ bộ">
                    <Select
                        size="large"
                        allowClear
                        placeholder="Chọn nhóm máu sơ bộ (nếu có)"
                        disabled={!editableVitals}
                        value={v.preliminaryBloodType || undefined}
                        onChange={(val) => set('preliminaryBloodType', val ?? '')}
                        options={BLOOD_GROUPS_DISPLAY.map((g) => ({ label: g, value: g }))}
                    />
                </Field>

                <Field label="Thể tích máu chỉ định" required error={errors.targetVolume}>
                    <Select
                        size="large"
                        placeholder="Chọn thể tích"
                        disabled={!editableConclusion}
                        options={VOLUME_OPTIONS}
                        value={v.targetVolume || undefined}
                        status={errors.targetVolume ? 'error' : undefined}
                        onChange={(val) => set('targetVolume', val)}
                    />
                </Field>

                <div className="sc-form-grid">
                    <Field label="Nhóm máu (ABO)" required error={errors.bloodType}>
                        <Select
                            size="large"
                            placeholder="Chọn nhóm máu"
                            disabled={!editableConclusion}
                            options={ABO_OPTIONS}
                            value={v.bloodType || undefined}
                            status={errors.bloodType ? 'error' : undefined}
                            onChange={(val) => set('bloodType', val)}
                        />
                    </Field>
                    <Field label="Yếu tố Rh" required error={errors.rhFactor}>
                        <Select
                            size="large"
                            placeholder="Chọn Rh"
                            disabled={!editableConclusion}
                            options={RH_OPTIONS}
                            value={v.rhFactor || undefined}
                            status={errors.rhFactor ? 'error' : undefined}
                            onChange={(val) => set('rhFactor', val)}
                        />
                    </Field>
                </div>
                {editableConclusion && detail.donor.bloodType && (
                    <div className="sc-muted" style={{ marginBottom: 16 }}>
                        Hồ sơ đang ghi nhóm máu {detail.donor.bloodType}
                        {detail.donor.rhFactor ?? ''}. Nếu chỉnh sửa, thay đổi sẽ được ghi nhật ký.
                    </div>
                )}

                <Field label="Ghi chú khám lâm sàng" error={errors.notes}>
                    <Input.TextArea
                        rows={3}
                        maxLength={500}
                        disabled={!editableVitals}
                        placeholder="Nhập ghi chú nếu có..."
                        value={v.notes}
                        status={errors.notes ? 'error' : undefined}
                        onChange={(e) => set('notes', e.target.value)}
                    />
                </Field>

                <Field label="Lý do tạm hoãn / không đạt" error={errors.deferralReason}>
                    <Input.TextArea
                        rows={2}
                        maxLength={500}
                        disabled={!editableConclusion}
                        placeholder="Bắt buộc khi kết luận Tạm hoãn hoặc Không đạt"
                        value={v.deferralReason}
                        status={errors.deferralReason ? 'error' : undefined}
                        onChange={(e) => set('deferralReason', e.target.value)}
                    />
                </Field>

                <Field label="Ngày hết hạn tạm hoãn (nếu chọn Tạm hoãn)">
                    <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
                        <DatePicker
                            size="large"
                            format="DD/MM/YYYY"
                            disabled={!editableConclusion}
                            disabledDate={(d) => d.isBefore(dayjs().add(1, 'day').startOf('day'))}
                            value={v.deferralUntil ? dayjs(v.deferralUntil) : null}
                            onChange={(d) => set('deferralUntil', d ? d.format('YYYY-MM-DD') : '')}
                            placeholder="Chọn ngày kết thúc tạm hoãn"
                        />
                        {editableConclusion && (
                            <>
                                <Button size="small" onClick={() => set('deferralUntil', dayjs().add(3, 'month').format('YYYY-MM-DD'))}>
                                    +3 tháng
                                </Button>
                                <Button size="small" onClick={() => set('deferralUntil', dayjs().add(6, 'month').format('YYYY-MM-DD'))}>
                                    +6 tháng
                                </Button>
                                <Button size="small" onClick={() => set('deferralUntil', dayjs().add(12, 'month').format('YYYY-MM-DD'))}>
                                    +12 tháng
                                </Button>
                            </>
                        )}
                    </div>
                </Field>
            </SectionCard>

            <SectionCard className="sc-conclusion-card">
                {errors._form && (
                    <Alert
                        type="error"
                        showIcon
                        title={errors._form}
                        style={{ marginBottom: 16 }}
                    />
                )}
                <div className="sc-conclusion">
                    <div>
                        <b>Kết luận sàng lọc (Bác sĩ)</b>
                        <div className="sc-muted">
                            {editableConclusion
                                ? 'Đưa ra quyết định để hoàn tất hồ sơ.'
                                : c.screeningStatus === 'PENDING'
                                  ? 'Chỉ Bác sĩ khám sàng lọc mới được đưa ra kết luận cuối cùng.'
                                  : 'Hồ sơ đã có kết luận.'}
                        </div>
                    </div>

                    {editableConclusion ? (
                        <div className="sc-actions">
                            <Button
                                type="primary"
                                size="large"
                                icon={<CheckOutlined />}
                                loading={pending === 'QUALIFIED'}
                                disabled={save.isPending || detail.donor.isPermanentlyDeferred}
                                onClick={() => submit('QUALIFIED')}
                            >
                                Đạt tiêu chuẩn
                            </Button>
                            <Button
                                color="orange"
                                variant="solid"
                                size="large"
                                loading={pending === 'DEFERRED'}
                                disabled={save.isPending}
                                onClick={() => submit('DEFERRED')}
                            >
                                Tạm hoãn
                            </Button>
                            <Button
                                type="primary"
                                danger
                                size="large"
                                loading={pending === 'UNQUALIFIED'}
                                disabled={save.isPending}
                                onClick={() => submit('UNQUALIFIED')}
                            >
                                Không đạt (Cấm vĩnh viễn)
                            </Button>
                        </div>
                    ) : (
                        c.screeningStatus !== 'PENDING' && (
                            <Alert
                                style={{ flex: 1 }}
                                type={c.screeningStatus === 'QUALIFIED' ? 'success' : c.screeningStatus === 'DEFERRED' ? 'warning' : 'error'}
                                showIcon
                                title={`${meta.label}${c.doctorName ? ` - ${c.doctorName}` : ''} - ${fmtDateTime(c.screenedAt)}`}
                                description={
                                    c.screeningStatus === 'QUALIFIED'
                                        ? 'Đã chuyển sang phòng lấy máu.'
                                        : `${c.deferralReason ?? ''}${c.deferralUntil ? ` (Tạm hoãn đến ${dayjs(c.deferralUntil).format('DD/MM/YYYY')})` : ''}`
                                }
                            />
                        )
                    )}
                </div>
            </SectionCard>
        </>
    )
}
