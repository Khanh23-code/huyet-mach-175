import { useMemo, useState } from 'react'
import { Alert, Button, DatePicker, Empty, Form, Input, InputNumber, Select, Tabs, message } from 'antd'
import { BarcodeOutlined, PlusOutlined, PrinterOutlined } from '@ant-design/icons'
import dayjs, { type Dayjs } from 'dayjs'
import { parseApiError } from '@/services/apiError'
import { PageContainer, PageHeader, SectionCard } from '@/shared/components'
import { useComponentTypes, useRegisterExternal, useStorageLocations } from '../hooks'
import {
    BLOOD_GROUP_OPTIONS,
    COMPONENT_LABEL,
    locationOptions,
    splitBloodGroup,
    storageHint,
} from '../format'
import BagLabel, { type LabelData } from '../components/BagLabel'
import InternalBagIntakeTab from '../components/InternalBagIntakeTab'
import LabelsPrintModal from '../components/LabelsPrintModal'
import type { ComponentCode, RegisterExternalResponse } from '../types'
import './InventoryPages.css'

interface FormValues {
    externalUnitName: string
    externalCode: string
    componentTypeCode: ComponentCode
    externalDin?: string
    externalProductCode?: string
    bloodGroup: string
    volumeMl: number
    collectedAt: Dayjs
    expiredAt?: Dayjs
    receivedTemperature: number
    storageLocationId: string
    intakeInspectionNote?: string
}

const EXTERNAL_TEMP_POLICY: Record<
    ComponentCode,
    { min: number; max: number; defaultTemp: number; defaultVol: number; hint: string }
> = {
    WB: { min: 2, max: 10, defaultTemp: 4.5, defaultVol: 350, hint: 'Cho phép 2.0 đến 10.0°C' },
    PRBC: { min: 2, max: 10, defaultTemp: 4.5, defaultVol: 250, hint: 'Cho phép 2.0 đến 10.0°C' },
    PLT: { min: 20, max: 24, defaultTemp: 22.0, defaultVol: 60, hint: 'Cho phép 20.0 đến 24.0°C' },
    FFP: { min: -80, max: -18, defaultTemp: -25.0, defaultVol: 200, hint: 'Yêu cầu đông lạnh ≤ -18.0°C' },
}

const COMPONENT_OPTIONS: { value: ComponentCode; label: string }[] = [
    { value: 'WB', label: COMPONENT_LABEL.WB },
    { value: 'PRBC', label: COMPONENT_LABEL.PRBC },
    { value: 'FFP', label: COMPONENT_LABEL.FFP },
    { value: 'PLT', label: COMPONENT_LABEL.PLT },
]

const toLabel = (r: RegisterExternalResponse): LabelData => ({
    barcode: r.barcode,
    isQuarantine: true,
    volumeMl: r.volumeMl,
    collectedAt: r.collectedAt,
    expiredAt: r.expiredAt,
    componentName: r.componentTypeName,
})

export default function ExternalBagPage() {
    const [form] = Form.useForm<FormValues>()
    const [result, setResult] = useState<RegisterExternalResponse | null>(null)
    const [printOpen, setPrintOpen] = useState(false)

    const componentTypeCode: ComponentCode = Form.useWatch('componentTypeCode', form) ?? 'WB'

    const register = useRegisterExternal()
    const { data: locData, isLoading: locLoading } = useStorageLocations()
    const { data: componentTypes } = useComponentTypes()

    const tempPolicy = EXTERNAL_TEMP_POLICY[componentTypeCode]
    const locations = useMemo(
        () => locationOptions(locData?.items ?? [], componentTypeCode, 'QUARANTINE', componentTypes),
        [locData, componentTypeCode, componentTypes],
    )

    const defaultLifeDays = (code: ComponentCode) => {
        const cfg = componentTypes?.find((c) => c.typeCode.toUpperCase() === code)
        if (cfg?.lifeDays) return cfg.lifeDays
        return ({ WB: 35, PRBC: 42, FFP: 365, PLT: 5 })[code]
    }

    const handleComponentChange = (nextCode: ComponentCode) => {
        const nextPolicy = EXTERNAL_TEMP_POLICY[nextCode]
        const collectedAt = form.getFieldValue('collectedAt') as Dayjs | undefined
        form.setFieldsValue({
            componentTypeCode: nextCode,
            receivedTemperature: nextPolicy.defaultTemp,
            volumeMl: nextPolicy.defaultVol,
            storageLocationId: undefined,
            ...(collectedAt ? { expiredAt: collectedAt.add(defaultLifeDays(nextCode), 'day') } : {}),
        })
    }

    const handleCollectedAtChange = (value: Dayjs | null) => {
        if (!value) return
        const currentExp = form.getFieldValue('expiredAt') as Dayjs | undefined
        if (!currentExp) {
            form.setFieldValue('expiredAt', value.add(defaultLifeDays(componentTypeCode), 'day'))
        }
    }

    const onFinish = async (v: FormValues) => {
        const { bloodType, rhFactor } = splitBloodGroup(v.bloodGroup)
        try {
            const r = await register.mutateAsync({
                externalUnitName: v.externalUnitName.trim(),
                externalCode: v.externalCode.trim(),
                componentTypeCode: v.componentTypeCode,
                externalDin: v.externalDin?.trim() || undefined,
                externalProductCode: v.externalProductCode?.trim() || undefined,
                bloodType,
                rhFactor,
                volumeMl: v.volumeMl,
                collectedAt: v.collectedAt.toISOString(),
                expiredAt: v.expiredAt ? v.expiredAt.toISOString() : undefined,
                receivedTemperature: v.receivedTemperature,
                storageLocationId: v.storageLocationId,
                intakeInspectionNote: v.intakeInspectionNote?.trim() || undefined,
            })
            setResult(r)
            message.success(`Đã tiếp nhận túi nguồn ngoài mã ${r.barcode}`)
        } catch (e) {
            message.error(parseApiError(e).message)
        }
    }

    const reset = () => {
        setResult(null)
        form.resetFields()
    }

    const externalContent = (
        <div className="inv-grid">
            <SectionCard
                title="Thông tin túi máu nguồn ngoài"
                subtitle="Hỗ trợ tiếp nhận đa chế phẩm (máu toàn phần, hồng cầu, huyết tương đông lạnh, tiểu cầu) và kiểm tra chuỗi lạnh theo từng loại."
            >
                <Form
                    form={form}
                    layout="vertical"
                    size="large"
                    requiredMark
                    initialValues={{
                        componentTypeCode: 'WB',
                        volumeMl: 350,
                        receivedTemperature: 4.5,
                    }}
                    onFinish={onFinish}
                    disabled={!!result}
                >
                    <div className="inv-form-row">
                        <Form.Item
                            name="externalUnitName"
                            label="Đơn vị cung cấp"
                            rules={[
                                { required: true, whitespace: true, message: 'Vui lòng nhập đơn vị cung cấp' },
                                { max: 150, message: 'Tối đa 150 ký tự' },
                            ]}
                        >
                            <Input placeholder="VD: Viện Huyết học - Truyền máu TW" autoComplete="off" />
                        </Form.Item>
                        <Form.Item
                            name="externalCode"
                            label="Mã túi của đơn vị ngoài"
                            rules={[
                                { required: true, whitespace: true, message: 'Vui lòng nhập hoặc quét mã túi gốc' },
                                { max: 100, message: 'Tối đa 100 ký tự' },
                            ]}
                        >
                            <Input prefix={<BarcodeOutlined />} placeholder="Quét hoặc nhập mã trên túi" autoComplete="off" />
                        </Form.Item>
                    </div>

                    <div className="inv-form-row">
                        <Form.Item
                            name="componentTypeCode"
                            label="Loại chế phẩm máu"
                            rules={[{ required: true, message: 'Vui lòng chọn loại chế phẩm' }]}
                        >
                            <Select options={COMPONENT_OPTIONS} onChange={handleComponentChange} />
                        </Form.Item>
                        <Form.Item
                            name="bloodGroup"
                            label="Nhóm máu trên nhãn gốc"
                            rules={[{ required: true, message: 'Vui lòng chọn nhóm máu' }]}
                        >
                            <Select placeholder="Chọn nhóm máu..." options={BLOOD_GROUP_OPTIONS} />
                        </Form.Item>
                    </div>

                    <div className="inv-form-row">
                        <Form.Item name="externalDin" label="Mã định danh DIN gốc (nếu có)">
                            <Input placeholder="VD: W000026123456" maxLength={30} autoComplete="off" />
                        </Form.Item>
                        <Form.Item name="externalProductCode" label="Mã sản phẩm nhãn gốc (nếu có)">
                            <Input placeholder="VD: E0306V00" maxLength={20} autoComplete="off" />
                        </Form.Item>
                    </div>

                    <div className="inv-form-row">
                        <Form.Item
                            name="volumeMl"
                            label="Thể tích thực (ml)"
                            rules={[{ required: true, message: 'Vui lòng nhập thể tích' }]}
                        >
                            <InputNumber style={{ width: '100%' }} min={30} max={600} precision={0} addonAfter="ml" />
                        </Form.Item>
                        <Form.Item
                            name="receivedTemperature"
                            label="Nhiệt độ tiếp nhận (°C)"
                            extra={tempPolicy.hint}
                            rules={[
                                { required: true, message: 'Vui lòng nhập nhiệt độ tiếp nhận' },
                                {
                                    validator: (_, val: number | undefined) => {
                                        if (val == null) return Promise.resolve()
                                        if (val < tempPolicy.min || val > tempPolicy.max) {
                                            return Promise.reject(
                                                new Error(`Nhiệt độ tiếp nhận phải trong khoảng ${tempPolicy.min}.0°C đến ${tempPolicy.max}.0°C`),
                                            )
                                        }
                                        return Promise.resolve()
                                    },
                                },
                            ]}
                        >
                            <InputNumber
                                style={{ width: '100%' }}
                                min={tempPolicy.min}
                                max={tempPolicy.max}
                                step={0.5}
                                precision={1}
                                placeholder={`VD: ${tempPolicy.defaultTemp}`}
                            />
                        </Form.Item>
                    </div>

                    <div className="inv-form-row">
                        <Form.Item
                            name="collectedAt"
                            label="Thời gian thu thập / điều chế"
                            rules={[
                                { required: true, message: 'Vui lòng chọn thời gian thu thập' },
                                {
                                    validator: (_, value: Dayjs | undefined) =>
                                        !value || !value.isAfter(dayjs())
                                            ? Promise.resolve()
                                            : Promise.reject(new Error('Thời gian thu thập không được ở tương lai')),
                                },
                            ]}
                        >
                            <DatePicker
                                style={{ width: '100%' }}
                                showTime={{ format: 'HH:mm' }}
                                format="DD/MM/YYYY HH:mm"
                                placeholder="Chọn ngày giờ thu thập"
                                disabledDate={(d) => d.isAfter(dayjs(), 'day')}
                                onChange={handleCollectedAtChange}
                            />
                        </Form.Item>
                        <Form.Item
                            name="expiredAt"
                            label="Hạn sử dụng trên nhãn gốc"
                            extra="Tự tính theo chế phẩm hoặc chỉnh đúng theo nhãn gốc"
                            rules={[
                                { required: true, message: 'Vui lòng chọn hạn sử dụng' },
                                {
                                    validator: (_, value: Dayjs | undefined) =>
                                        !value || value.isAfter(dayjs())
                                            ? Promise.resolve()
                                            : Promise.reject(new Error('Hạn sử dụng phải lớn hơn thời điểm hiện tại')),
                                },
                            ]}
                        >
                            <DatePicker
                                style={{ width: '100%' }}
                                showTime={{ format: 'HH:mm' }}
                                format="DD/MM/YYYY HH:mm"
                                placeholder="Chọn hạn sử dụng"
                                disabledDate={(d) => d.isBefore(dayjs().startOf('day'))}
                            />
                        </Form.Item>
                    </div>

                    <Form.Item
                        name="storageLocationId"
                        label="Vị trí lưu trữ (Biệt trữ chờ xác nhận)"
                        extra={`Chỉ hiển thị tủ phân khu Biệt trữ phù hợp ${COMPONENT_LABEL[componentTypeCode]} (${storageHint(componentTypeCode, componentTypes)})`}
                        rules={[{ required: true, message: 'Vui lòng chọn vị trí lưu trữ' }]}
                    >
                        <Select
                            style={{ width: '100%' }}
                            popupMatchSelectWidth={false}
                            placeholder="Chọn tủ / ngăn biệt trữ..."
                            loading={locLoading}
                            options={locations}
                            notFoundContent={`Không có tủ Biệt trữ phù hợp cho ${COMPONENT_LABEL[componentTypeCode]} đang trống`}
                        />
                    </Form.Item>

                    <Form.Item name="intakeInspectionNote" label="Ghi chú kiểm tra cảm quan lúc tiếp nhận (tùy chọn)">
                        <Input.TextArea
                            rows={2}
                            maxLength={500}
                            placeholder="VD: Túi nguyên vẹn, không tan máu, không cục đông, thùng lạnh đạt chuẩn..."
                        />
                    </Form.Item>

                    <Button type="primary" htmlType="submit" block icon={<BarcodeOutlined />} loading={register.isPending}>
                        Tiếp nhận &amp; Khởi tạo mã nội viện
                    </Button>
                </Form>
            </SectionCard>

            <SectionCard
                title="Mã định danh & Barcode nội viện"
                subtitle="Mã EXT-… sẽ hiển thị sau khi tiếp nhận thành công."
            >
                {!result ? (
                    <Empty
                        image={<BarcodeOutlined style={{ fontSize: 64, color: 'var(--c-text-muted)' }} />}
                        description='Điền thông tin túi máu nguồn ngoài và bấm "Tiếp nhận" để khởi tạo mã.'
                    />
                ) : (
                    <div className="inv-result">
                        <Alert type="success" showIcon title={result.message} />
                        <BagLabel bag={toLabel(result)} />
                        <div className="inv-actions">
                            <Button type="primary" icon={<PrinterOutlined />} onClick={() => setPrintOpen(true)}>
                                In tem nhãn
                            </Button>
                            <Button icon={<PlusOutlined />} onClick={reset}>
                                Nhập túi tiếp theo
                            </Button>
                        </div>
                        <Alert
                            type="info"
                            showIcon
                            title={`Túi đã lưu tại ${result.storageLocationName}. Vui lòng thực hiện Định nhóm máu xác nhận lại tại màn hình Xét nghiệm túi máu trước khi chuyển vào Kho an toàn.`}
                        />
                    </div>
                )}
            </SectionCard>
        </div>
    )

    return (
        <PageContainer>
            <PageHeader
                breadcrumb={[{ title: 'Túi máu & Kho' }, { title: 'Tiếp nhận túi máu' }]}
                title="Tiếp nhận túi máu vào kho Biệt trữ"
                subtitle="Tiếp nhận túi máu nội viện theo thùng vận chuyển hoặc tiếp nhận đa chế phẩm từ đơn vị ngoài."
            />

            <Tabs
                defaultActiveKey="internal"
                items={[
                    {
                        key: 'internal',
                        label: 'Tiếp nhận máu nội viện',
                        children: <InternalBagIntakeTab />,
                    },
                    {
                        key: 'external',
                        label: 'Tiếp nhận từ đơn vị ngoài',
                        children: externalContent,
                    },
                ]}
            />

            {result && <LabelsPrintModal open={printOpen} labels={[toLabel(result)]} onClose={() => setPrintOpen(false)} />}
        </PageContainer>
    )
}
