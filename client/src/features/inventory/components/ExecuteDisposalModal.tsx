import { useEffect } from 'react'
import { Alert, Form, Input, Modal, Select } from 'antd'
import { formatMl } from '@/shared/utils/volumePolicy'
import { DISPOSAL_METHOD_OPTIONS } from '../disposalsFormat'
import type { DisposalMethod, DisposalRecord, ExecuteDisposalRequest } from '../disposalsTypes'

interface Props {
    record: Pick<DisposalRecord, 'disposalId' | 'disposalCode' | 'totalBags' | 'totalVolumeMl' | 'reasonText'> | null
    submitting: boolean
    onClose: () => void
    onSubmit: (id: string, body: ExecuteDisposalRequest) => Promise<void>
}

interface FormValues {
    disposalMethod: DisposalMethod
    witnessName: string
    wasteHandoverDocNo?: string
    executionNotes?: string
}

export default function ExecuteDisposalModal({ record, submitting, onClose, onSubmit }: Props) {
    const [form] = Form.useForm<FormValues>()
    const selectedMethod = Form.useWatch('disposalMethod', form)
    const isContractor = selectedMethod === 'LICENSED_CONTRACTOR'

    useEffect(() => {
        if (record) {
            form.resetFields()
        }
    }, [record, form])

    const handleOk = async () => {
        if (!record) return
        const values = await form.validateFields()
        await onSubmit(record.disposalId, {
            disposalMethod: values.disposalMethod,
            witnessName: values.witnessName.trim(),
            wasteHandoverDocNo: values.wasteHandoverDocNo?.trim() || undefined,
            executionNotes: values.executionNotes?.trim() || undefined,
        })
    }

    return (
        <Modal
            open={record !== null}
            title={record ? `Xác nhận tiêu hủy vật lý - ${record.disposalCode}` : 'Xác nhận tiêu hủy vật lý'}
            okText="Xác nhận đã tiêu hủy"
            cancelText="Hủy"
            okButtonProps={{ danger: true, loading: submitting }}
            confirmLoading={submitting}
            onOk={handleOk}
            onCancel={onClose}
            destroyOnHidden
            width={560}
            style={{ top: 24, paddingBottom: 24 }}
        >
            {record && (
                <>
                    <Alert
                        type="warning"
                        showIcon
                        style={{ marginBottom: 16 }}
                        title="Thao tác không thể hoàn tác"
                        description={
                            <span>
                                Lô gồm <strong>{record.totalBags} túi máu</strong>
                                {record.totalVolumeMl != null && record.totalVolumeMl > 0
                                    ? ` (${formatMl(record.totalVolumeMl)})`
                                    : ''}{' '}
                                (Lý do: {record.reasonText}) sẽ chuyển vĩnh viễn sang trạng thái <strong>Đã tiêu hủy</strong> và giải phóng vị trí lưu trữ.
                            </span>
                        }
                    />

                    <Form<FormValues> form={form} layout="vertical" requiredMark="optional">
                        <Form.Item
                            name="disposalMethod"
                            label="Phương pháp tiêu hủy"
                            rules={[{ required: true, message: 'Vui lòng chọn phương pháp tiêu hủy.' }]}
                        >
                            <Select
                                placeholder="Chọn phương pháp xử lý thực tế"
                                options={DISPOSAL_METHOD_OPTIONS}
                            />
                        </Form.Item>

                        <Form.Item
                            name="witnessName"
                            label="Người chứng kiến tiêu hủy"
                            rules={[
                                { required: true, whitespace: true, message: 'Vui lòng nhập họ tên người chứng kiến.' },
                                { max: 150, message: 'Không được vượt quá 150 ký tự.' },
                            ]}
                        >
                            <Input
                                maxLength={150}
                                placeholder="Họ và tên người chứng kiến (VD: Điều dưỡng trưởng / Đại diện kiểm soát nhiễm khuẩn)"
                            />
                        </Form.Item>

                        <Form.Item
                            name="wasteHandoverDocNo"
                            label={
                                isContractor
                                    ? 'Số biên bản bàn giao chất thải y tế (bắt buộc)'
                                    : 'Số biên bản bàn giao chất thải y tế (nếu có)'
                            }
                            rules={[
                                ...(isContractor
                                    ? [
                                          {
                                              required: true,
                                              whitespace: true,
                                              message: 'Vui lòng nhập số biên bản bàn giao cho đơn vị xử lý chất thải y tế.',
                                          },
                                      ]
                                    : []),
                                { max: 100, message: 'Không được vượt quá 100 ký tự.' },
                            ]}
                        >
                            <Input
                                maxLength={100}
                                placeholder="VD: BBCT-2027-0102"
                            />
                        </Form.Item>

                        <Form.Item
                            name="executionNotes"
                            label="Ghi chú thực thi (nếu có)"
                            rules={[{ max: 500, message: 'Không được vượt quá 500 ký tự.' }]}
                        >
                            <Input.TextArea
                                rows={3}
                                maxLength={500}
                                showCount
                                placeholder="Ghi nhận thêm về mẻ hấp, lò đốt hoặc điều kiện bàn giao thực tế..."
                            />
                        </Form.Item>
                    </Form>
                </>
            )}
        </Modal>
    )
}
