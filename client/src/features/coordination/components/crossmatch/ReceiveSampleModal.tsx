import { useEffect } from 'react'
import { Alert, Checkbox, DatePicker, Form, Input, Modal, Select } from 'antd'
import dayjs, { type Dayjs } from 'dayjs'
import {
    SAMPLE_CONDITION_OPTIONS,
    type CreatePatientSampleRequest,
    type PatientSampleCondition,
} from '../../crossmatchTypes'

interface Props {
    open: boolean
    requestId: string
    requestCode: string
    patientName: string
    defaultHasRecent: boolean
    submitting: boolean
    onClose: () => void
    onSubmit: (body: CreatePatientSampleRequest) => Promise<void>
}

interface FormValues {
    collectedAt: Dayjs
    condition: PatientSampleCondition
    hasRecentTransfusionOrPregnancy: boolean
    rejectionNotes?: string
    storageLocationNote?: string
}

export default function ReceiveSampleModal({
    open,
    requestId,
    requestCode,
    patientName,
    defaultHasRecent,
    submitting,
    onClose,
    onSubmit,
}: Props) {
    const [form] = Form.useForm<FormValues>()
    const condition = Form.useWatch('condition', form)
    const hasRecent = Form.useWatch('hasRecentTransfusionOrPregnancy', form)
    const isRejected = condition !== undefined && condition !== 'ACCEPTABLE'

    useEffect(() => {
        if (open) {
            form.setFieldsValue({
                collectedAt: dayjs().subtract(10, 'minute'),
                condition: 'ACCEPTABLE',
                hasRecentTransfusionOrPregnancy: defaultHasRecent,
                rejectionNotes: '',
                storageLocationNote: '',
            })
        }
    }, [open, defaultHasRecent, form])

    const handleOk = async () => {
        const values = await form.validateFields()
        await onSubmit({
            requestId,
            collectedAt: values.collectedAt.toISOString(),
            condition: values.condition,
            hasRecentTransfusionOrPregnancy: values.hasRecentTransfusionOrPregnancy,
            rejectionNotes: values.rejectionNotes?.trim() || undefined,
            storageLocationNote: values.storageLocationNote?.trim() || undefined,
        })
    }

    return (
        <Modal
            open={open}
            title={`Tiếp nhận ống mẫu máu bệnh nhân - ${requestCode}`}
            okText={isRejected ? 'Ghi nhận từ chối mẫu' : 'Tiếp nhận mẫu'}
            cancelText="Hủy"
            okButtonProps={{ danger: isRejected, loading: submitting }}
            confirmLoading={submitting}
            onOk={handleOk}
            onCancel={onClose}
            destroyOnHidden
            width={560}
            style={{ top: 24, paddingBottom: 24 }}
        >
            <Alert
                type="info"
                showIcon
                style={{ marginBottom: 16 }}
                title={`Người bệnh: ${patientName}`}
                description={
                    hasRecent
                        ? 'Bệnh nhân có tiền sử truyền máu hoặc mang thai trong 3 tháng gần đây: hệ thống sẽ áp dụng hạn hiệu lực mẫu 72 giờ kể từ lúc lấy mẫu và lưu mẫu 7 ngày.'
                        : 'Hệ thống sẽ tự động ghi nhận mốc lưu giữ ống mẫu máu bệnh nhân 7 ngày kể từ lúc lấy mẫu theo quy định Thông tư 26.'
                }
            />

            <Form<FormValues> form={form} layout="vertical" requiredMark="optional">
                <Form.Item
                    name="collectedAt"
                    label="Thời điểm lấy mẫu máu bệnh nhân tại khoa lâm sàng"
                    rules={[{ required: true, message: 'Vui lòng chọn thời điểm lấy mẫu.' }]}
                >
                    <DatePicker
                        showTime
                        format="DD/MM/YYYY HH:mm"
                        style={{ width: '100%' }}
                        disabledDate={(current) => Boolean(current && current.isAfter(dayjs(), 'day'))}
                    />
                </Form.Item>

                <Form.Item
                    name="condition"
                    label="Đánh giá chất lượng & định danh ống mẫu"
                    rules={[{ required: true, message: 'Vui lòng chọn tình trạng mẫu.' }]}
                >
                    <Select options={SAMPLE_CONDITION_OPTIONS} />
                </Form.Item>

                <Form.Item name="hasRecentTransfusionOrPregnancy" valuePropName="checked">
                    <Checkbox>
                        Bệnh nhân có truyền máu hoặc mang thai trong vòng 3 tháng gần đây (áp dụng hạn mẫu 72 giờ)
                    </Checkbox>
                </Form.Item>

                {isRejected ? (
                    <Form.Item
                        name="rejectionNotes"
                        label="Lý do từ chối ống mẫu"
                        rules={[
                            { required: true, whitespace: true, message: 'Vui lòng nhập lý do từ chối mẫu.' },
                            { max: 300, message: 'Tối đa 300 ký tự.' },
                        ]}
                    >
                        <Input.TextArea
                            rows={3}
                            maxLength={300}
                            showCount
                            placeholder="Mô tả chi tiết lý do từ chối và yêu cầu khoa lâm sàng lấy mẫu lại..."
                        />
                    </Form.Item>
                ) : (
                    <Form.Item
                        name="storageLocationNote"
                        label="Vị trí lưu mẫu đối chứng 7 ngày (tùy chọn)"
                        rules={[{ max: 150, message: 'Tối đa 150 ký tự.' }]}
                    >
                        <Input maxLength={150} placeholder="VD: Tủ lưu mẫu 4°C - Khay BN-02" />
                    </Form.Item>
                )}
            </Form>
        </Modal>
    )
}
