import { useEffect } from 'react'
import { Alert, Checkbox, Form, Input, Modal, Radio, Select } from 'antd'
import type { AboGroup, RhValue } from '@/shared/types/medical'
import { formatDateTime } from '@/shared/formatters/date'
import type {
    AntibodyScreenResult,
    PatientBloodSampleDto,
    RecordImmunohematologyTestRequest,
} from '../../crossmatchTypes'

interface Props {
    open: boolean
    requestId: string
    requestCode: string
    patientName: string
    historicalBloodGroup?: string | null
    validSamples: PatientBloodSampleDto[]
    submitting: boolean
    onClose: () => void
    onSubmit: (body: RecordImmunohematologyTestRequest) => Promise<void>
}

interface FormValues {
    sampleId: string
    aboForward?: AboGroup
    aboReverse?: AboGroup
    confirmedRh?: RhValue
    antibodyScreenResult?: AntibodyScreenResult
    antibodyDetails?: string
    resolveHistoricalDiscrepancy?: boolean
    discrepancyNotes?: string
    notes?: string
}

const ABO_OPTIONS: Array<{ label: string; value: AboGroup }> = [
    { label: 'Nhóm A', value: 'A' },
    { label: 'Nhóm B', value: 'B' },
    { label: 'Nhóm AB', value: 'AB' },
    { label: 'Nhóm O', value: 'O' },
]

const RH_OPTIONS: Array<{ label: string; value: RhValue }> = [
    { label: 'Rh Dương (+)', value: 'POSITIVE' },
    { label: 'Rh Âm (-)', value: 'NEGATIVE' },
]

const ANTIBODY_OPTIONS: Array<{ label: string; value: AntibodyScreenResult }> = [
    { label: 'Âm tính', value: 'NEGATIVE' },
    { label: 'Vùng xám / Nghi ngờ', value: 'GRAYZONE' },
    { label: 'Dương tính', value: 'POSITIVE' },
]

export default function ImmunohematologyModal({
    open,
    requestId,
    requestCode,
    patientName,
    historicalBloodGroup,
    validSamples,
    submitting,
    onClose,
    onSubmit,
}: Props) {
    const [form] = Form.useForm<FormValues>()
    const aboForward = Form.useWatch('aboForward', form)
    const aboReverse = Form.useWatch('aboReverse', form)
    const confirmedRh = Form.useWatch('confirmedRh', form)
    const antibodyResult = Form.useWatch('antibodyScreenResult', form)
    const resolveDiscrepancy = Form.useWatch('resolveHistoricalDiscrepancy', form)

    const isAboMismatch = Boolean(aboForward && aboReverse && aboForward !== aboReverse)
    const computedGroup =
        aboForward && aboReverse && aboForward === aboReverse && confirmedRh
            ? `${aboForward}${confirmedRh === 'POSITIVE' ? '+' : '-'}`
            : null
    const hasHistoricalConflict = Boolean(
        historicalBloodGroup && computedGroup && historicalBloodGroup !== computedGroup,
    )

    useEffect(() => {
        if (open) {
            form.resetFields()
            if (validSamples.length > 0) {
                form.setFieldsValue({ sampleId: validSamples[0].sampleId })
            }
        }
    }, [open, validSamples, form])

    const handleOk = async () => {
        const values = await form.validateFields()
        if (!values.aboForward || !values.aboReverse || !values.confirmedRh || !values.antibodyScreenResult) {
            return
        }
        await onSubmit({
            requestId,
            sampleId: values.sampleId,
            aboForward: values.aboForward,
            aboReverse: values.aboReverse,
            confirmedRh: values.confirmedRh,
            antibodyScreenResult: values.antibodyScreenResult,
            antibodyDetails: values.antibodyDetails?.trim() || undefined,
            resolveHistoricalDiscrepancy: Boolean(values.resolveHistoricalDiscrepancy),
            discrepancyNotes: values.discrepancyNotes?.trim() || undefined,
            notes: values.notes?.trim() || undefined,
        })
    }

    return (
        <Modal
            open={open}
            title={`Định nhóm 2 phương pháp & Kháng thể bất thường - ${requestCode}`}
            okText="Lưu kết quả định nhóm"
            cancelText="Hủy"
            okButtonProps={{ disabled: isAboMismatch || validSamples.length === 0, loading: submitting }}
            confirmLoading={submitting}
            onOk={handleOk}
            onCancel={onClose}
            destroyOnHidden
            width={620}
            style={{ top: 24, paddingBottom: 24 }}
        >
            <Alert
                type="info"
                showIcon
                style={{ marginBottom: 16 }}
                title={`Người bệnh: ${patientName}`}
                description={
                    historicalBloodGroup
                        ? `Nhóm máu khẳng định lịch sử trên hồ sơ bệnh nhân: ${historicalBloodGroup}. Hệ thống sẽ tự động đối chiếu và chặn nếu có bất đồng.`
                        : 'Bệnh nhân chưa có nhóm máu khẳng định trong hồ sơ lịch sử. Sau khi lưu, kết quả này sẽ được cập nhật vào hồ sơ bệnh nhân.'
                }
            />

            <Form<FormValues> form={form} layout="vertical" requiredMark="optional">
                <Form.Item
                    name="sampleId"
                    label="Ống mẫu máu bệnh nhân sử dụng"
                    rules={[{ required: true, message: 'Vui lòng chọn ống mẫu còn hiệu lực.' }]}
                >
                    <Select
                        placeholder="Chọn ống mẫu máu đạt chuẩn"
                        options={validSamples.map((s) => ({
                            value: s.sampleId,
                            label: `${s.sampleCode} - Lấy lúc ${formatDateTime(s.collectedAt)}${
                                s.expiresAt ? ` (Hạn 72h: ${formatDateTime(s.expiresAt)})` : ''
                            }`,
                        }))}
                    />
                </Form.Item>

                <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 12 }}>
                    <Form.Item
                        name="aboForward"
                        label="Định nhóm ABO - Phương pháp hồng cầu mẫu"
                        rules={[{ required: true, message: 'Bắt buộc chọn kết quả hồng cầu mẫu.' }]}
                    >
                        <Select placeholder="Chọn nhóm ABO" options={ABO_OPTIONS} />
                    </Form.Item>
                    <Form.Item
                        name="aboReverse"
                        label="Định nhóm ABO - Phương pháp huyết thanh mẫu"
                        rules={[{ required: true, message: 'Bắt buộc chọn kết quả huyết thanh mẫu.' }]}
                    >
                        <Select placeholder="Chọn nhóm ABO" options={ABO_OPTIONS} />
                    </Form.Item>
                </div>

                {isAboMismatch && (
                    <Alert
                        type="error"
                        showIcon
                        style={{ marginBottom: 16 }}
                        title="Lệch kết quả giữa 2 phương pháp định nhóm ABO"
                        description="Kết quả hồng cầu mẫu và huyết thanh mẫu không khớp nhau. Không thể lưu — vui lòng kiểm tra lại mẫu và thuốc thử."
                    />
                )}

                <Form.Item
                    name="confirmedRh"
                    label="Định nhóm yếu tố Rh(D)"
                    rules={[{ required: true, message: 'Bắt buộc chọn kết quả yếu tố Rh(D).' }]}
                >
                    <Radio.Group optionType="button" buttonStyle="solid" options={RH_OPTIONS} />
                </Form.Item>

                {hasHistoricalConflict && (
                    <Alert
                        type="error"
                        showIcon
                        style={{ marginBottom: 16 }}
                        title={`Cảnh báo bất đồng nhóm máu với hồ sơ lịch sử (${historicalBloodGroup} khác ${computedGroup})`}
                        description={
                            <div style={{ display: 'grid', gap: 8, marginTop: 6 }}>
                                <span>
                                    Nếu chưa xác minh nguyên nhân bất đồng, hệ thống sẽ ghi nhận cảnh báo đỏ và CHẶN thực hiện phản ứng chéo. Chỉ tích xác minh bên dưới sau khi đã đối chiếu định danh bệnh nhân và kiểm tra lại mẫu đối chứng.
                                </span>
                                <Form.Item name="resolveHistoricalDiscrepancy" valuePropName="checked" style={{ marginBottom: 0 }}>
                                    <Checkbox>Đã xác minh lại mẫu máu và định danh bệnh nhân, xác nhận cập nhật nhóm máu mới</Checkbox>
                                </Form.Item>
                                {resolveDiscrepancy && (
                                    <Form.Item
                                        name="discrepancyNotes"
                                        rules={[
                                            {
                                                required: true,
                                                whitespace: true,
                                                message: 'Vui lòng nhập biên bản xác minh bất đồng (tối thiểu 5 ký tự).',
                                            },
                                            { min: 5, message: 'Tối thiểu 5 ký tự.' },
                                        ]}
                                        style={{ marginBottom: 0 }}
                                    >
                                        <Input.TextArea
                                            rows={2}
                                            maxLength={500}
                                            placeholder="Ghi rõ kết quả đối chiếu mẫu mới / nguyên nhân sai lệch hồ sơ cũ..."
                                        />
                                    </Form.Item>
                                )}
                            </div>
                        }
                    />
                )}

                <Form.Item
                    name="antibodyScreenResult"
                    label="Sàng lọc kháng thể bất thường"
                    rules={[{ required: true, message: 'Bắt buộc chọn kết quả sàng lọc kháng thể bất thường.' }]}
                >
                    <Radio.Group optionType="button" buttonStyle="solid" options={ANTIBODY_OPTIONS} />
                </Form.Item>

                {antibodyResult && antibodyResult !== 'NEGATIVE' && (
                    <Form.Item
                        name="antibodyDetails"
                        label="Chi tiết kháng thể bất thường"
                        rules={[
                            { required: true, whitespace: true, message: 'Vui lòng nhập chi tiết kháng thể bất thường.' },
                            { max: 300, message: 'Tối đa 300 ký tự.' },
                        ]}
                    >
                        <Input maxLength={300} placeholder="VD: Ghi nhận Anti-E, cần chọn đơn vị hồng cầu âm tính kháng nguyên E..." />
                    </Form.Item>
                )}

                <Form.Item
                    name="notes"
                    label="Ghi chú phòng xét nghiệm (tùy chọn)"
                    rules={[{ max: 500, message: 'Tối đa 500 ký tự.' }]}
                >
                    <Input.TextArea rows={2} maxLength={500} placeholder="Ghi chú bổ sung nếu có..." />
                </Form.Item>
            </Form>
        </Modal>
    )
}
