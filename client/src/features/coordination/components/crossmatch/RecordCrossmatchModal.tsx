import { useEffect } from 'react'
import { Alert, Button, Form, Input, Modal, Radio, Select } from 'antd'
import { CheckCircleOutlined } from '@ant-design/icons'
import { formatDateTime } from '@/shared/formatters/date'
import {
    CROSSMATCH_PHASE_OPTIONS,
    type CrossmatchAllocationItemDto,
    type CrossmatchPhaseResult,
    type PatientBloodSampleDto,
    type RecordCrossmatchTestRequest,
} from '../../crossmatchTypes'

interface Props {
    allocation: CrossmatchAllocationItemDto | null
    validSamples: PatientBloodSampleDto[]
    submitting: boolean
    onClose: () => void
    onSubmit: (body: RecordCrossmatchTestRequest) => Promise<void>
}

interface FormValues {
    sampleId: string
    saline22CResult: CrossmatchPhaseResult
    incubation37CResult: CrossmatchPhaseResult
    ahgGelcardResult: CrossmatchPhaseResult
    autoControlResult: CrossmatchPhaseResult
    notes?: string
}

export default function RecordCrossmatchModal({
    allocation,
    validSamples,
    submitting,
    onClose,
    onSubmit,
}: Props) {
    const [form] = Form.useForm<FormValues>()
    const saline22C = Form.useWatch('saline22CResult', form)
    const incubation37C = Form.useWatch('incubation37CResult', form)
    const ahgGelcard = Form.useWatch('ahgGelcardResult', form)
    const autoControl = Form.useWatch('autoControlResult', form)

    const isAlreadyDispatched = Boolean(
        allocation &&
            (allocation.allocationStatus === 'ISSUED' ||
                allocation.allocationStatus === 'COMPLETED' ||
                allocation.issuedAt),
    )
    const hasAnyIncompatible =
        saline22C === 'INCOMPATIBLE' ||
        incubation37C === 'INCOMPATIBLE' ||
        ahgGelcard === 'INCOMPATIBLE' ||
        autoControl === 'INCOMPATIBLE'

    useEffect(() => {
        if (allocation) {
            const latest = allocation.latestCrossmatch
            form.setFieldsValue({
                sampleId: latest?.sampleId || validSamples[0]?.sampleId,
                saline22CResult: latest?.saline22CResult ?? 'PENDING',
                incubation37CResult: latest?.incubation37CResult ?? 'PENDING',
                ahgGelcardResult: latest?.ahgGelcardResult ?? 'PENDING',
                autoControlResult: latest?.autoControlResult ?? 'PENDING',
                notes: latest?.notes ?? '',
            })
        }
    }, [allocation, validSamples, form])

    const handleSetAllCompatible = () => {
        form.setFieldsValue({
            saline22CResult: 'COMPATIBLE',
            incubation37CResult: 'COMPATIBLE',
            ahgGelcardResult: 'COMPATIBLE',
            autoControlResult: 'COMPATIBLE',
        })
    }

    const handleOk = async () => {
        if (!allocation) return
        const values = await form.validateFields()
        await onSubmit({
            allocationId: allocation.allocationId,
            sampleId: values.sampleId,
            saline22CResult: values.saline22CResult,
            incubation37CResult: values.incubation37CResult,
            ahgGelcardResult: values.ahgGelcardResult,
            autoControlResult: values.autoControlResult,
            notes: values.notes?.trim() || undefined,
        })
    }

    return (
        <Modal
            open={allocation !== null}
            title={
                allocation
                    ? `Phản ứng chéo 3 môi trường - Túi ${allocation.barcode} (${allocation.bagBloodGroup})`
                    : 'Phản ứng chéo 3 môi trường'
            }
            okText="Lưu kết quả phản ứng chéo"
            cancelText="Hủy"
            okButtonProps={{ danger: hasAnyIncompatible, disabled: validSamples.length === 0, loading: submitting }}
            confirmLoading={submitting}
            onOk={handleOk}
            onCancel={onClose}
            destroyOnHidden
            width={620}
            style={{ top: 24, paddingBottom: 24 }}
        >
            {allocation && (
                <>
                    <div
                        style={{
                            display: 'flex',
                            justifyContent: 'space-between',
                            alignItems: 'center',
                            gap: 12,
                            marginBottom: 14,
                            flexWrap: 'wrap',
                        }}
                    >
                        <div style={{ fontSize: 'var(--text-sm)', color: 'var(--c-text-secondary)' }}>
                            Chế phẩm: <strong>{allocation.componentName}</strong> ({allocation.volumeMl} ml) - Nhóm{' '}
                            <strong>{allocation.bagBloodGroup}</strong>
                        </div>
                        <Button
                            size="small"
                            icon={<CheckCircleOutlined />}
                            onClick={handleSetAllCompatible}
                        >
                            Đặt toàn bộ Hòa hợp
                        </Button>
                    </div>

                    {isAlreadyDispatched && hasAnyIncompatible && (
                        <Alert
                            type="error"
                            showIcon
                            style={{ marginBottom: 16 }}
                            title="BÁO ĐỘNG ĐỎ HỒI CỨU: Túi máu này đã xuất kho!"
                            description="Khi lưu kết quả KHÔNG HÒA HỢP cho túi máu đã xuất kho, hệ thống sẽ ngay lập tức phát Cảnh báo khẩn cấp (hộp đỏ) tới khoa lâm sàng và Ngân hàng máu để DỪNG TRUYỀN khẩn cấp."
                        />
                    )}

                    <Form<FormValues> form={form} layout="vertical" requiredMark="optional">
                        <Form.Item
                            name="sampleId"
                            label="Ống mẫu máu bệnh nhân sử dụng"
                            rules={[{ required: true, message: 'Vui lòng chọn ống mẫu còn hiệu lực.' }]}
                        >
                            <Select
                                options={validSamples.map((s) => ({
                                    value: s.sampleId,
                                    label: `${s.sampleCode} - Lấy lúc ${formatDateTime(s.collectedAt)}`,
                                }))}
                            />
                        </Form.Item>

                        <Form.Item
                            name="saline22CResult"
                            label="1. Môi trường nước muối sinh lý 22°C"
                            rules={[{ required: true }]}
                        >
                            <Radio.Group optionType="button" buttonStyle="solid" options={CROSSMATCH_PHASE_OPTIONS} />
                        </Form.Item>

                        <Form.Item
                            name="incubation37CResult"
                            label="2. Môi trường ủ 37°C"
                            rules={[{ required: true }]}
                        >
                            <Radio.Group optionType="button" buttonStyle="solid" options={CROSSMATCH_PHASE_OPTIONS} />
                        </Form.Item>

                        <Form.Item
                            name="ahgGelcardResult"
                            label="3. Môi trường kháng globulin người (AHG / Gelcard)"
                            rules={[{ required: true }]}
                        >
                            <Radio.Group optionType="button" buttonStyle="solid" options={CROSSMATCH_PHASE_OPTIONS} />
                        </Form.Item>

                        <Form.Item
                            name="autoControlResult"
                            label="4. Ống tự chứng"
                            rules={[{ required: true }]}
                        >
                            <Radio.Group optionType="button" buttonStyle="solid" options={CROSSMATCH_PHASE_OPTIONS} />
                        </Form.Item>

                        <Form.Item
                            name="notes"
                            label="Ghi chú chuyên môn (tùy chọn)"
                            rules={[{ max: 500, message: 'Tối đa 500 ký tự.' }]}
                        >
                            <Input.TextArea
                                rows={2}
                                maxLength={500}
                                placeholder="Ghi nhận thêm về cường độ ngưng kết, lưu đoạn dây túi 7 ngày..."
                            />
                        </Form.Item>
                    </Form>
                </>
            )}
        </Modal>
    )
}
