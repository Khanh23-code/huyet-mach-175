import { useMemo, useState } from 'react'
import { Alert, Button, Checkbox, Empty, Form, Input, InputNumber, Select, Table, message } from 'antd'
import { BarcodeOutlined, CheckCircleOutlined, ReloadOutlined } from '@ant-design/icons'
import { parseApiError } from '@/services/apiError'
import { BloodGroupTag, SectionCard, StatusPill } from '@/shared/components'
import { formatDateTime } from '@/shared/formatters/date'
import { useComponentTypes, useReceiveBloodBag, useStorageLocations } from '../hooks'
import { useBags } from '../stockHooks'
import { isLocationAtCapacity, locationOptions, storageHint } from '../format'
import type { ReceiveBloodBagResponse } from '../types'
import type { BloodBag } from '../stockTypes'

interface InternalFormValues {
    barcode: string
    intendedForPlatelets: boolean
    receivedTemperature: number
    storageLocationId: string
}

export default function InternalBagIntakeTab() {
    const [form] = Form.useForm<InternalFormValues>()
    const [result, setResult] = useState<ReceiveBloodBagResponse | null>(null)
    const intendedForPlatelets = Form.useWatch('intendedForPlatelets', form) ?? false
    const selectedBarcode = (Form.useWatch('barcode', form) ?? '').trim()

    const receive = useReceiveBloodBag()
    const { data: locData, isLoading: locLoading } = useStorageLocations()
    const { data: componentTypes } = useComponentTypes()
    const waitingQuery = useBags({ status: 'NEWLY_COLLECTED', pageNumber: 1, pageSize: 20 })

    const quarantineLocations = useMemo(() => {
        const all = locData?.items ?? []
        if (intendedForPlatelets) {
            return all
                .filter(
                    (l) =>
                        l.isActive &&
                        !l.isFull &&
                        !isLocationAtCapacity(l) &&
                        l.zone === 'QUARANTINE' &&
                        l.targetTemperature >= 20 &&
                        l.targetTemperature <= 24,
                )
                .map((l) => {
                    const cap = l.maxCapacity != null ? ` - ${l.currentBagsCount}/${l.maxCapacity} túi` : ''
                    return {
                        value: l.locationId,
                        label: `${l.refrigeratorName} - ${l.shelfNumber} (${l.targetTemperature}°C - Biệt trữ tách PLT${cap})`,
                    }
                })
        }
        return locationOptions(all, 'WB', 'QUARANTINE', componentTypes)
    }, [locData, intendedForPlatelets, componentTypes])

    const handlePlateletToggle = (checked: boolean) => {
        form.setFieldsValue({
            intendedForPlatelets: checked,
            receivedTemperature: checked ? 22.0 : 4.0,
            storageLocationId: undefined,
        })
    }

    const handlePickWaitingBag = (bag: BloodBag) => {
        setResult(null)
        form.setFieldValue('barcode', bag.barcode)
    }

    const onFinish = async (v: InternalFormValues) => {
        try {
            const res = await receive.mutateAsync({
                barcode: v.barcode.trim(),
                receivedTemperature: v.receivedTemperature,
                storageLocationId: v.storageLocationId,
                intendedForPlatelets: Boolean(v.intendedForPlatelets),
            })
            setResult(res)
            message.success(res.message || `Đã tiếp nhận túi máu ${res.barcode} vào kho biệt trữ.`)
            form.resetFields(['barcode'])
            void waitingQuery.refetch()
        } catch (e) {
            message.error(parseApiError(e).message)
        }
    }

    const tempMin = intendedForPlatelets ? 20 : 2
    const tempMax = intendedForPlatelets ? 24 : 10
    const tempExtra = intendedForPlatelets
        ? 'Chuẩn TT 26 tách tiểu cầu: 20.0 đến 24.0°C (trong vòng ≤ 8 giờ từ lúc lấy máu)'
        : 'Chuẩn vận chuyển máu toàn phần / hồng cầu: 2.0 đến 10.0°C'
    const locationExtra = intendedForPlatelets
        ? 'Chỉ hiển thị tủ Biệt trữ chờ xét nghiệm nhiệt độ 20°C đến 24°C'
        : `Chỉ hiển thị tủ Biệt trữ chờ xét nghiệm phù hợp máu toàn phần (${storageHint('WB', componentTypes)})`

    return (
        <div className="inv-grid">
            <SectionCard
                title="Tiếp nhận túi máu nội viện"
                subtitle="Kiểm tra nhiệt độ bàn giao chuỗi lạnh và cất túi vào tủ Biệt trữ chờ xét nghiệm."
            >
                <Form
                    form={form}
                    layout="vertical"
                    size="large"
                    requiredMark
                    initialValues={{ intendedForPlatelets: false, receivedTemperature: 4.0 }}
                    onFinish={onFinish}
                >
                    <Form.Item
                        name="barcode"
                        label="Mã barcode túi máu nội viện"
                        rules={[{ required: true, whitespace: true, message: 'Vui lòng quét hoặc chọn mã túi máu' }]}
                    >
                        <Input
                            prefix={<BarcodeOutlined />}
                            placeholder="Quét barcode hoặc chọn túi ở bảng bên phải..."
                            autoComplete="off"
                            allowClear
                        />
                    </Form.Item>

                    <Form.Item name="intendedForPlatelets" valuePropName="checked" style={{ marginBottom: 12 }}>
                        <Checkbox onChange={(e) => handlePlateletToggle(e.target.checked)}>
                            Dự kiến tách tiểu cầu (TT 26: vận chuyển 20–24°C trong ≤ 8 giờ sau thu gom)
                        </Checkbox>
                    </Form.Item>

                    <div className="inv-form-row">
                        <Form.Item
                            name="receivedTemperature"
                            label="Nhiệt độ bàn giao (°C)"
                            extra={tempExtra}
                            rules={[
                                { required: true, message: 'Vui lòng nhập nhiệt độ bàn giao' },
                                {
                                    validator: (_, val: number | undefined) => {
                                        if (val == null) return Promise.resolve()
                                        if (val < tempMin || val > tempMax) {
                                            return Promise.reject(
                                                new Error(`Nhiệt độ phải nằm trong khoảng ${tempMin}.0°C đến ${tempMax}.0°C`),
                                            )
                                        }
                                        return Promise.resolve()
                                    },
                                },
                            ]}
                        >
                            <InputNumber
                                style={{ width: '100%' }}
                                min={tempMin}
                                max={tempMax}
                                step={0.1}
                                precision={1}
                                placeholder={intendedForPlatelets ? 'VD: 22.0' : 'VD: 4.5'}
                            />
                        </Form.Item>

                        <Form.Item
                            name="storageLocationId"
                            label="Vị trí lưu trữ (Biệt trữ chờ xét nghiệm)"
                            extra={locationExtra}
                            rules={[{ required: true, message: 'Vui lòng chọn ngăn tủ biệt trữ' }]}
                        >
                            <Select
                                style={{ width: '100%' }}
                                popupMatchSelectWidth={false}
                                placeholder="Chọn tủ / ngăn biệt trữ..."
                                loading={locLoading}
                                options={quarantineLocations}
                                notFoundContent={
                                    intendedForPlatelets
                                        ? 'Không có tủ Biệt trữ 20–24°C còn chỗ'
                                        : 'Không có tủ Biệt trữ phù hợp đang trống'
                                }
                            />
                        </Form.Item>
                    </div>

                    <Button
                        type="primary"
                        htmlType="submit"
                        block
                        icon={<CheckCircleOutlined />}
                        loading={receive.isPending}
                    >
                        Xác nhận tiếp nhận vào kho biệt trữ
                    </Button>
                </Form>

                {result && (
                    <Alert
                        style={{ marginTop: 16 }}
                        type="success"
                        showIcon
                        title={`Đã tiếp nhận túi ${result.barcode} (${result.receivedTemperature}°C)`}
                        description={`Túi đã chuyển sang trạng thái Chờ xét nghiệm (READY_TESTING) tại ${result.storageLocationName}.`}
                    />
                )}
            </SectionCard>

            <SectionCard
                title={`Túi máu nội viện chờ tiếp nhận (${waitingQuery.data?.totalCount ?? 0})`}
                subtitle="Bấm vào túi máu mới thu gom để điền nhanh mã barcode vào biểu mẫu."
                extra={
                    <Button
                        size="small"
                        icon={<ReloadOutlined spin={waitingQuery.isFetching} />}
                        onClick={() => void waitingQuery.refetch()}
                    >
                        Làm mới
                    </Button>
                }
            >
                <Table<BloodBag>
                    size="small"
                    rowKey="bagId"
                    loading={waitingQuery.isLoading}
                    dataSource={waitingQuery.data?.items ?? []}
                    pagination={{ pageSize: 8, hideOnSinglePage: true }}
                    locale={{
                        emptyText: (
                            <Empty
                                image={Empty.PRESENTED_IMAGE_SIMPLE}
                                description="Hiện không có túi máu nội viện nào đang chờ tiếp nhận."
                            />
                        ),
                    }}
                    columns={[
                        {
                            title: 'Mã túi',
                            dataIndex: 'barcode',
                            render: (v: string) => <span className="inv-mono">{v}</span>,
                        },
                        {
                            title: 'Nhóm',
                            dataIndex: 'bloodGroup',
                            width: 75,
                            align: 'center',
                            render: (g: string) => <BloodGroupTag value={g} size="sm" />,
                        },
                        {
                            title: 'Thể tích / Giờ lấy',
                            key: 'meta',
                            render: (_, row) => (
                                <div style={{ fontSize: 'var(--text-xs)' }}>
                                    <div>
                                        <strong>{row.volumeMl} ml</strong> - <StatusPill tone="info" dot={false}>{row.componentTypeCode}</StatusPill>
                                    </div>
                                    <div style={{ color: 'var(--c-text-muted)' }}>Lấy: {formatDateTime(row.collectedAt)}</div>
                                </div>
                            ),
                        },
                        {
                            title: '',
                            key: 'pick',
                            width: 105,
                            align: 'right',
                            render: (_, row) => {
                                const isSelected = selectedBarcode.toLowerCase() === row.barcode.trim().toLowerCase()
                                return (
                                    <Button
                                        size="small"
                                        className="inv-pick-btn"
                                        disabled={isSelected}
                                        onClick={() => handlePickWaitingBag(row)}
                                    >
                                        {isSelected ? 'Đang chọn' : 'Chọn'}
                                    </Button>
                                )
                            },
                        },
                    ]}
                />
            </SectionCard>
        </div>
    )
}
