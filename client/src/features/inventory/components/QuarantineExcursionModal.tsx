import { useEffect } from 'react'
import { Alert, App, DatePicker, Form, Input, InputNumber, Modal } from 'antd'
import { WarningOutlined } from '@ant-design/icons'
import dayjs, { type Dayjs } from 'dayjs'
import { parseApiError } from '@/services/apiError'
import { useQuarantineExcursion } from '../stockHooks'
import type { StorageLocation } from '../types'

interface Props {
    location: StorageLocation | null
    initialTemperature?: number
    onClose: () => void
}

interface FormValues {
    observedTemperature: number
    startedAt: Dayjs
    reason: string
}

export default function QuarantineExcursionModal({ location, initialTemperature, onClose }: Props) {
    const { message } = App.useApp()
    const [form] = Form.useForm<FormValues>()
    const quarantineM = useQuarantineExcursion()

    useEffect(() => {
        if (location) {
            form.setFieldsValue({
                observedTemperature: initialTemperature ?? location.latestRecordedTemperature ?? location.targetTemperature,
                startedAt: dayjs().subtract(30, 'minute'),
                reason: '',
            })
        }
    }, [form, initialTemperature, location])

    const handleOk = async () => {
        if (!location) return
        try {
            const values = await form.validateFields()
            const res = await quarantineM.mutateAsync({
                locationId: location.locationId,
                body: {
                    observedTemperature: values.observedTemperature,
                    startedAt: values.startedAt.toISOString(),
                    reason: values.reason.trim(),
                },
            })
            message.success(res.message || `Đã phong tỏa tủ và lập biên bản sự cố ${res.incidentCode}.`)
            form.resetFields()
            onClose()
        } catch (err) {
            if (err && typeof err === 'object' && 'errorFields' in err) return
            message.error(parseApiError(err).message)
        }
    }

    return (
        <Modal
            open={location !== null}
            title={
                location
                    ? `Phong tỏa sự cố chuỗi lạnh - ${location.refrigeratorName} (${location.shelfNumber})`
                    : 'Phong tỏa sự cố chuỗi lạnh'
            }
            okText="Xác nhận phong tỏa hàng loạt"
            cancelText="Hủy"
            width={580}
            style={{ top: 24, paddingBottom: 24 }}
            okButtonProps={{ danger: true, loading: quarantineM.isPending }}
            onCancel={onClose}
            onOk={() => void handleOk()}
            destroyOnHidden
        >
            {location && (
                <div style={{ display: 'grid', gap: 14 }}>
                    <Alert
                        type="error"
                        showIcon
                        icon={<WarningOutlined />}
                        title={`Cảnh báo tác động: Khóa hàng loạt ${location.currentBagsCount} túi máu đang lưu trong tủ`}
                        description="Toàn bộ túi máu đang bảo quản trong ngăn tủ này sẽ tự động chuyển sang trạng thái Tạm khóa (hủy đặt giữ nếu đang giữ chỗ) và phát Cảnh báo khẩn cấp (hộp đỏ) tới Trưởng khoa & Ban Giám đốc."
                    />

                    <Form form={form} layout="vertical" requiredMark>
                        <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 12 }}>
                            <Form.Item
                                name="observedTemperature"
                                label="Nhiệt độ đo lúc phát hiện (°C)"
                                rules={[{ required: true, message: 'Vui lòng nhập nhiệt độ đo được' }]}
                            >
                                <InputNumber style={{ width: '100%' }} min={-80} max={50} step={0.1} precision={1} addonAfter="°C" />
                            </Form.Item>
                            <Form.Item
                                name="startedAt"
                                label="Thời điểm bắt đầu sự cố (ước tính)"
                                rules={[{ required: true, message: 'Vui lòng chọn thời điểm bắt đầu' }]}
                            >
                                <DatePicker
                                    style={{ width: '100%' }}
                                    showTime={{ format: 'HH:mm' }}
                                    format="DD/MM/YYYY HH:mm"
                                    disabledDate={(d) => d.isAfter(dayjs(), 'day')}
                                />
                            </Form.Item>
                        </div>

                        <Form.Item
                            name="reason"
                            label="Mô tả nguyên nhân sự cố"
                            rules={[
                                { required: true, whitespace: true, message: 'Vui lòng mô tả nguyên nhân sự cố' },
                                { max: 500, message: 'Tối đa 500 ký tự' },
                            ]}
                        >
                            <Input.TextArea
                                rows={3}
                                maxLength={500}
                                showCount
                                placeholder="VD: Mất điện khu kho lạnh 45 phút, cửa tủ hở gioăng làm nhiệt độ tăng lên 11.5°C..."
                            />
                        </Form.Item>
                    </Form>
                </div>
            )}
        </Modal>
    )
}
