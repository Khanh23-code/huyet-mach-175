import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { Alert, Button, Checkbox, Empty, Form, Input, InputNumber, Select, Table, message } from 'antd'
import type { ColumnsType } from 'antd/es/table'
import { BarcodeOutlined, CheckCircleOutlined, ReloadOutlined, RightOutlined } from '@ant-design/icons'
import { useQueryClient } from '@tanstack/react-query'
import { parseApiError } from '@/services/apiError'
import { BloodGroupTag, SectionCard, StatusPill } from '@/shared/components'
import { formatDateTime } from '@/shared/formatters/date'
import { formatMl } from '@/shared/utils/volumePolicy'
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

interface TransportBoxGroup {
    handoverId: string
    handoverCode: string
    boxCode: string
    temperatureMode: string
    dispatchedTemperatureCelsius?: number | null
    dispatchedAt?: string | null
    bags: BloodBag[]
    totalVolumeMl: number
}

const EXPAND_COLLAPSE_MS = 240

export default function InternalBagIntakeTab() {
    const [form] = Form.useForm<InternalFormValues>()
    const [result, setResult] = useState<ReceiveBloodBagResponse | null>(null)
    const [mountedExpandedKeys, setMountedExpandedKeys] = useState<string[]>([])
    const [openExpandedKeys, setOpenExpandedKeys] = useState<string[]>([])
    const collapseTimersRef = useRef<Record<string, number>>({})
    const queryClient = useQueryClient()

    const intendedForPlatelets = Form.useWatch('intendedForPlatelets', form) ?? false
    const selectedBarcode = (Form.useWatch('barcode', form) ?? '').trim()

    const receive = useReceiveBloodBag()
    const { data: locData, isLoading: locLoading } = useStorageLocations()
    const { data: componentTypes } = useComponentTypes()
    const waitingQuery = useBags({
        status: 'NEWLY_COLLECTED',
        onlyTransportDispatched: true,
        pageNumber: 1,
        pageSize: 100,
    })

    useEffect(() => {
        const timers = collapseTimersRef.current
        return () => {
            Object.values(timers).forEach((id) => window.clearTimeout(id))
        }
    }, [])

    const toggleBoxRow = useCallback(
        (key: string) => {
            const existingTimer = collapseTimersRef.current[key]
            if (existingTimer) {
                window.clearTimeout(existingTimer)
                delete collapseTimersRef.current[key]
            }

            if (openExpandedKeys.includes(key)) {
                setOpenExpandedKeys((prev) => prev.filter((k) => k !== key))
                collapseTimersRef.current[key] = window.setTimeout(() => {
                    setMountedExpandedKeys((prev) => prev.filter((k) => k !== key))
                    delete collapseTimersRef.current[key]
                }, EXPAND_COLLAPSE_MS)
            } else {
                setMountedExpandedKeys((prev) => (prev.includes(key) ? prev : [...prev, key]))
                window.requestAnimationFrame(() => {
                    window.requestAnimationFrame(() => {
                        setOpenExpandedKeys((prev) => (prev.includes(key) ? prev : [...prev, key]))
                    })
                })
            }
        },
        [openExpandedKeys],
    )

    const boxGroups = useMemo<TransportBoxGroup[]>(() => {
        const map = new Map<string, TransportBoxGroup>()
        for (const bag of waitingQuery.data?.items ?? []) {
            const handoverId = bag.transportHandoverId
            if (!handoverId) continue

            let group = map.get(handoverId)
            if (!group) {
                group = {
                    handoverId,
                    handoverCode: bag.transportHandoverCode || '—',
                    boxCode: bag.transportBoxCode || 'Chưa rõ mã thùng',
                    temperatureMode: bag.transportTemperatureMode || 'COLD_2_TO_6',
                    dispatchedTemperatureCelsius: bag.transportDispatchedTemperatureCelsius,
                    dispatchedAt: bag.transportDispatchedAt,
                    bags: [],
                    totalVolumeMl: 0,
                }
                map.set(handoverId, group)
            }
            group.bags.push(bag)
            group.totalVolumeMl += bag.volumeMl
        }

        return Array.from(map.values()).sort((a, b) => {
            const ta = a.dispatchedAt ? new Date(a.dispatchedAt).getTime() : 0
            const tb = b.dispatchedAt ? new Date(b.dispatchedAt).getTime() : 0
            return tb - ta
        })
    }, [waitingQuery.data])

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
                        label: `${l.refrigeratorName} - ${l.shelfNumber} (${l.targetTemperature}°C - Biệt trữ tách tiểu cầu${cap})`,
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

    const handlePickWaitingBag = useCallback(
        (bag: BloodBag) => {
            setResult(null)
            const isPltBox = bag.transportTemperatureMode === 'AMBIENT_20_TO_24_PLT'
            const currentPlt = Boolean(form.getFieldValue('intendedForPlatelets'))
            const suggestedTemp =
                bag.transportDispatchedTemperatureCelsius != null
                    ? bag.transportDispatchedTemperatureCelsius
                    : isPltBox
                      ? 22.0
                      : 4.0

            form.setFieldsValue({
                barcode: bag.barcode,
                intendedForPlatelets: isPltBox,
                receivedTemperature: suggestedTemp,
                ...(currentPlt !== isPltBox ? { storageLocationId: undefined } : {}),
            })
        },
        [form],
    )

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
            await Promise.all([
                waitingQuery.refetch(),
                queryClient.invalidateQueries({ queryKey: ['donation', 'transport-handovers'] }),
            ])
        } catch (e) {
            message.error(parseApiError(e).message)
        }
    }

    const bagColumns: ColumnsType<BloodBag> = useMemo(
        () => [
            {
                title: 'Mã túi',
                dataIndex: 'barcode',
                render: (v: string) => <span className="inv-mono">{v}</span>,
            },
            {
                title: 'Nhóm',
                dataIndex: 'bloodGroup',
                width: 72,
                align: 'center',
                render: (g: string) => <BloodGroupTag value={g} size="sm" />,
            },
            {
                title: 'Thể tích / Giờ lấy',
                key: 'meta',
                render: (_, row) => (
                    <div style={{ fontSize: 'var(--text-xs)' }}>
                        <div>
                            <strong>{row.volumeMl} ml</strong> -{' '}
                            <StatusPill tone="info" dot={false}>
                                {row.componentTypeName || row.componentTypeCode}
                            </StatusPill>
                        </div>
                        <div style={{ color: 'var(--c-text-muted)' }}>Lấy: {formatDateTime(row.collectedAt)}</div>
                    </div>
                ),
            },
            {
                title: '',
                key: 'pick',
                width: 100,
                align: 'right',
                render: (_, row) => {
                    const isSelected = selectedBarcode.toLowerCase() === row.barcode.trim().toLowerCase()
                    return (
                        <Button
                            size="small"
                            className="inv-pick-btn"
                            disabled={isSelected}
                            onClick={(e) => {
                                e.stopPropagation()
                                handlePickWaitingBag(row)
                            }}
                        >
                            {isSelected ? 'Đang chọn' : 'Chọn'}
                        </Button>
                    )
                },
            },
        ],
        [handlePickWaitingBag, selectedBarcode],
    )

    const boxColumns: ColumnsType<TransportBoxGroup> = useMemo(
        () => [
            {
                title: 'Thùng / Biên bản',
                key: 'box',
                render: (_, g) => (
                    <div style={{ display: 'grid', gap: 2 }}>
                        <div style={{ fontWeight: 700, color: 'var(--c-text)' }}>{g.boxCode}</div>
                        <span className="inv-mono" style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                            {g.handoverCode}
                        </span>
                    </div>
                ),
            },
            {
                title: 'Chế độ & Nhiệt xuất',
                key: 'temp',
                render: (_, g) => (
                    <div style={{ fontSize: 'var(--text-xs)' }}>
                        <div style={{ fontWeight: 600 }}>
                            {g.temperatureMode === 'AMBIENT_20_TO_24_PLT'
                                ? '20–24°C (Tách tiểu cầu)'
                                : '2–6°C (Bảo quản lạnh)'}
                        </div>
                        <div style={{ color: 'var(--c-text-muted)' }}>
                            {g.dispatchedTemperatureCelsius != null ? `Xuất: ${g.dispatchedTemperatureCelsius}°C` : '—'}
                            {g.dispatchedAt ? ` - ${formatDateTime(g.dispatchedAt)}` : ''}
                        </div>
                    </div>
                ),
            },
            {
                title: 'Chờ tiếp nhận',
                key: 'count',
                width: 135,
                align: 'right',
                render: (_, g) => (
                    <div style={{ display: 'grid', gap: 4, justifyItems: 'end' }}>
                        <StatusPill tone="warning" dot={false}>
                            {g.bags.length} túi
                        </StatusPill>
                        <span style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                            {formatMl(g.totalVolumeMl)}
                        </span>
                    </div>
                ),
            },
        ],
        [],
    )

    const renderExpandedBoxBags = useCallback(
        (group: TransportBoxGroup) => (
            <div
                className={`inv-expand-collapse ${
                    openExpandedKeys.includes(group.handoverId) ? 'is-open' : ''
                }`}
            >
                <div className="inv-expand-collapse__inner">
                    <div className="inv-expand-collapse__content">
                        <Table<BloodBag>
                            size="small"
                            rowKey="bagId"
                            columns={bagColumns}
                            dataSource={group.bags}
                            pagination={false}
                        />
                    </div>
                </div>
            </div>
        ),
        [bagColumns, openExpandedKeys],
    )

    const tempMin = intendedForPlatelets ? 20 : 2
    const tempMax = intendedForPlatelets ? 24 : 10
    const tempExtra = intendedForPlatelets
        ? 'Chuẩn TT 26 tách tiểu cầu: 20.0 đến 24.0°C (trong vòng ≤ 8 giờ từ lúc lấy máu)'
        : 'Chuẩn vận chuyển máu toàn phần / hồng cầu: 2.0 đến 10.0°C'
    const locationExtra = intendedForPlatelets
        ? 'Chỉ hiển thị tủ Biệt trữ chờ xét nghiệm nhiệt độ 20°C đến 24°C'
        : `Chỉ hiển thị tủ Biệt trữ chờ xét nghiệm phù hợp máu toàn phần (${storageHint('WB', componentTypes)})`

    const totalWaitingBags = waitingQuery.data?.totalCount ?? 0

    return (
        <div className="inv-grid">
            <SectionCard
                title="Tiếp nhận túi máu nội viện"
                subtitle="Kiểm tra nhiệt độ bàn giao chuỗi lạnh và cất từng túi vào tủ Biệt trữ chờ xét nghiệm."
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
                            placeholder="Quét barcode hoặc mở thùng bên phải để chọn túi..."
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
                        description={`Túi đã chuyển sang trạng thái Chờ xét nghiệm tại ${result.storageLocationName}.`}
                    />
                )}
            </SectionCard>

            <SectionCard
                title={`Thùng vận chuyển & túi máu chờ tiếp nhận (${boxGroups.length} thùng - ${totalWaitingBags} túi)`}
                subtitle="Chỉ hiển thị các túi máu đã được điểm hiến đóng thùng và lập biên bản vận chuyển. Bấm vào hàng thùng để mở danh sách túi."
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
                <Table<TransportBoxGroup>
                    className="inv-expand-table"
                    size="small"
                    rowKey="handoverId"
                    loading={waitingQuery.isLoading}
                    columns={boxColumns}
                    dataSource={boxGroups}
                    pagination={{ pageSize: 8, hideOnSinglePage: true }}
                    onRow={(record) => ({
                        onClick: () => toggleBoxRow(record.handoverId),
                        style: { cursor: 'pointer' },
                    })}
                    expandable={{
                        expandedRowKeys: mountedExpandedKeys,
                        expandIcon: ({ record }) => {
                            const isOpen = openExpandedKeys.includes(record.handoverId)
                            return (
                                <Button
                                    type="text"
                                    size="small"
                                    aria-label={isOpen ? 'Thu gọn danh sách túi máu' : 'Mở danh sách túi máu'}
                                    icon={
                                        <RightOutlined
                                            style={{
                                                fontSize: 11,
                                                transition: 'transform 0.24s ease',
                                                transform: isOpen ? 'rotate(90deg)' : 'rotate(0deg)',
                                            }}
                                        />
                                    }
                                    onClick={(e) => {
                                        e.stopPropagation()
                                        toggleBoxRow(record.handoverId)
                                    }}
                                />
                            )
                        },
                        expandedRowRender: renderExpandedBoxBags,
                    }}
                    locale={{
                        emptyText: (
                            <Empty
                                image={Empty.PRESENTED_IMAGE_SIMPLE}
                                description="Hiện chưa có thùng vận chuyển nào chờ tiếp nhận từ điểm hiến máu."
                            />
                        ),
                    }}
                />
            </SectionCard>
        </div>
    )
}
