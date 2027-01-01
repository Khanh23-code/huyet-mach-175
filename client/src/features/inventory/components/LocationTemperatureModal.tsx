import { useState } from 'react'
import { Alert, App, Button, Empty, Input, InputNumber, Modal, Table } from 'antd'
import { PlusOutlined, WarningOutlined } from '@ant-design/icons'
import { parseApiError } from '@/services/apiError'
import { StatusPill } from '@/shared/components'
import { formatDateTime } from '@/shared/formatters/date'
import { useRecordTemperature, useTemperatureLogs } from '../stockHooks'
import type { StorageLocation, StorageTemperatureLog } from '../types'

interface Props {
    location: StorageLocation | null
    canEdit: boolean
    onClose: () => void
    onTriggerExcursion: (location: StorageLocation, observedTemp: number) => void
}

function allowedRangeText(targetTemp: number): string {
    if (targetTemp <= -18) return '≤ -18.0°C'
    if (targetTemp >= 20 && targetTemp <= 24) return '20.0°C – 24.0°C'
    if (targetTemp >= 2 && targetTemp <= 6) return '2.0°C – 6.0°C'
    return `${targetTemp - 2}°C – ${targetTemp + 2}°C`
}

export default function LocationTemperatureModal({
    location,
    canEdit,
    onClose,
    onTriggerExcursion,
}: Props) {
    const { message } = App.useApp()
    const [temp, setTemp] = useState<number | null>(null)
    const [notes, setNotes] = useState('')
    const [lastOutOfRange, setLastOutOfRange] = useState<StorageTemperatureLog | null>(null)

    const logsQuery = useTemperatureLogs(location?.locationId ?? null)
    const recordM = useRecordTemperature()

    const effectiveTemp = temp ?? location?.targetTemperature ?? 4.0

    const handleRecord = async () => {
        if (!location || effectiveTemp === null) return
        try {
            const res = await recordM.mutateAsync({
                locationId: location.locationId,
                body: {
                    recordedTemperature: effectiveTemp,
                    notes: notes.trim() || undefined,
                },
            })
            setNotes('')
            if (res.isOutOfRange) {
                setLastOutOfRange(res)
                message.warning(`Cảnh báo: Nhiệt độ ${res.recordedTemperature}°C vượt ngưỡng chuẩn (${res.allowedRangeLabel})!`)
            } else {
                setLastOutOfRange(null)
                message.success(`Đã ghi nhận nhiệt độ ${res.recordedTemperature}°C (Đạt chuẩn).`)
            }
        } catch (err) {
            message.error(parseApiError(err).message)
        }
    }

    return (
        <Modal
            open={location !== null}
            onCancel={() => {
                setTemp(null)
                setNotes('')
                setLastOutOfRange(null)
                onClose()
            }}
            footer={null}
            width={780}
            style={{ top: 24, paddingBottom: 24 }}
            title={
                location
                    ? `Nhật ký nhiệt độ - ${location.refrigeratorName} (${location.shelfNumber})`
                    : 'Nhật ký nhiệt độ tủ'
            }
            destroyOnHidden
        >
            {location && (
                <div style={{ display: 'grid', gap: 16 }}>
                    <Alert
                        type="info"
                        showIcon
                        title={`Nhiệt độ mục tiêu: ${location.targetTemperature}°C - Ngưỡng an toàn: ${allowedRangeText(location.targetTemperature)}`}
                        description={`Hiện đang bảo quản ${location.currentBagsCount} túi máu trong ngăn tủ này.`}
                    />

                    {canEdit && (
                        <div
                            style={{
                                display: 'grid',
                                gap: 10,
                                padding: 14,
                                borderRadius: 10,
                                border: '1px solid var(--c-border)',
                                background: 'var(--c-surface-muted)',
                            }}
                        >
                            <div style={{ fontWeight: 600, fontSize: 13 }}>Ghi nhận nhiệt độ ca trực</div>
                            <div style={{ display: 'grid', gridTemplateColumns: '180px minmax(0, 1fr) auto', gap: 10, alignItems: 'center' }}>
                                <InputNumber
                                    style={{ width: '100%' }}
                                    min={-80}
                                    max={50}
                                    step={0.1}
                                    precision={1}
                                    addonAfter="°C"
                                    value={effectiveTemp}
                                    onChange={(v) => setTemp(typeof v === 'number' ? v : null)}
                                />
                                <Input
                                    maxLength={500}
                                    placeholder="Ghi chú ca trực (VD: Ca sáng 08:00, tủ ổn định)..."
                                    value={notes}
                                    onChange={(e) => setNotes(e.target.value)}
                                />
                                <Button
                                    type="primary"
                                    icon={<PlusOutlined />}
                                    loading={recordM.isPending}
                                    onClick={() => void handleRecord()}
                                >
                                    Lưu nhiệt độ
                                </Button>
                            </div>
                        </div>
                    )}

                    {lastOutOfRange && (
                        <Alert
                            type="error"
                            showIcon
                            icon={<WarningOutlined />}
                            title={`Nhiệt độ vừa ghi (${lastOutOfRange.recordedTemperature}°C) VƯỢT NGƯỠNG an toàn (${lastOutOfRange.allowedRangeLabel})!`}
                            description={
                                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 10, flexWrap: 'wrap' }}>
                                    <span>Nếu tủ gặp sự cố kéo dài hoặc hỏng lạnh, hãy kích hoạt phong tỏa ngay để chặn xuất máu hỏng.</span>
                                    {canEdit && (
                                        <Button
                                            size="small"
                                            type="primary"
                                            danger
                                            onClick={() => {
                                                const loc = location
                                                const val = lastOutOfRange.recordedTemperature
                                                setLastOutOfRange(null)
                                                onClose()
                                                onTriggerExcursion(loc, val)
                                            }}
                                        >
                                            Phong tỏa sự cố chuỗi lạnh
                                        </Button>
                                    )}
                                </div>
                            }
                        />
                    )}

                    <Table<StorageTemperatureLog>
                        size="small"
                        rowKey="logId"
                        loading={logsQuery.isLoading}
                        dataSource={logsQuery.data ?? []}
                        pagination={{ pageSize: 8, hideOnSinglePage: true }}
                        locale={{
                            emptyText: (
                                <Empty
                                    image={Empty.PRESENTED_IMAGE_SIMPLE}
                                    description="Chưa có bản ghi nhiệt độ nào cho tủ này."
                                />
                            ),
                        }}
                        columns={[
                            {
                                title: 'Thời điểm ghi',
                                dataIndex: 'recordedAt',
                                width: 155,
                                render: (v: string) => formatDateTime(v),
                            },
                            {
                                title: 'Nhiệt độ đo',
                                dataIndex: 'recordedTemperature',
                                width: 115,
                                align: 'right',
                                render: (v: number, r) => (
                                    <b style={{ color: r.isOutOfRange ? 'var(--c-danger)' : 'var(--c-text)' }}>
                                        {v}°C
                                    </b>
                                ),
                            },
                            {
                                title: 'Đánh giá',
                                dataIndex: 'isOutOfRange',
                                width: 135,
                                render: (out: boolean) => (
                                    <StatusPill tone={out ? 'danger' : 'success'}>
                                        {out ? 'Vượt ngưỡng' : 'Đạt chuẩn'}
                                    </StatusPill>
                                ),
                            },
                            { title: 'Người ghi', dataIndex: 'recordedByName', width: 150 },
                            {
                                title: 'Ghi chú',
                                dataIndex: 'notes',
                                render: (v?: string | null) => v || '—',
                            },
                        ]}
                    />
                </div>
            )}
        </Modal>
    )
}
