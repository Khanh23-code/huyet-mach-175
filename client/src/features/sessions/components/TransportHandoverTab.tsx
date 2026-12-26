import { useState } from 'react'
import { Alert, App, Button, Empty, Input, InputNumber, Modal, Radio, Table, Tag } from 'antd'
import { CheckCircleOutlined, InboxOutlined, ReloadOutlined } from '@ant-design/icons'
import { parseApiError } from '@/services/apiError'
import { fmtDateTime } from '@/shared/formatters/date'
import { formatMl } from '@/shared/utils/volumePolicy'
import { BloodGroupTag, SectionCard, StatusPill } from '@/shared/components'
import {
    useCreateTransportHandover,
    useEligibleTransportSessions,
    useReceiveTransportHandover,
    useTransportHandovers,
} from '../hooks'
import type {
    EligibleTransportSession,
    TransportHandover,
    TransportTemperatureMode,
} from '../types'

interface Props {
    campaignId?: string
    date?: string
    canDispatch: boolean
    canReceiveAtBbnk: boolean
}

export default function TransportHandoverTab({
    campaignId,
    date,
    canDispatch,
    canReceiveAtBbnk,
}: Props) {
    const { message } = App.useApp()
    const [selectedSessionIds, setSelectedSessionIds] = useState<string[]>([])
    const [boxCode, setBoxCode] = useState('')
    const [tempMode, setTempMode] = useState<TransportTemperatureMode>('COLD_2_TO_6')
    const [dispatchTemp, setDispatchTemp] = useState<number | null>(4.0)
    const [notes, setNotes] = useState('')

    const [receiveTarget, setReceiveTarget] = useState<TransportHandover | null>(null)
    const [receiveTemp, setReceiveTemp] = useState<number | null>(4.5)
    const [receiveNotes, setReceiveNotes] = useState('')

    const eligibleQuery = useEligibleTransportSessions({ campaignId, date })
    const handoversQuery = useTransportHandovers({ campaignId, date })
    const createM = useCreateTransportHandover()
    const receiveM = useReceiveTransportHandover()

    const eligible = eligibleQuery.data ?? []
    const handovers = handoversQuery.data ?? []

    const selectedSessions = eligible.filter((s) => selectedSessionIds.includes(s.sessionId))
    const selectedTotalMl = selectedSessions.reduce((sum, s) => sum + s.volumeMl, 0)

    const handleCreate = async () => {
        if (!canDispatch) return
        if (selectedSessionIds.length === 0) {
            message.warning('Vui lòng chọn ít nhất 1 túi máu đã thu gom để đóng thùng.')
            return
        }
        if (!boxCode.trim()) {
            message.warning('Vui lòng nhập mã thùng lạnh vận chuyển.')
            return
        }
        if (dispatchTemp === null || !Number.isFinite(dispatchTemp)) {
            message.warning('Vui lòng nhập nhiệt độ đo lúc đóng thùng.')
            return
        }

        try {
            const res = await createM.mutateAsync({
                campaignId,
                boxCode: boxCode.trim(),
                temperatureMode: tempMode,
                dispatchedTemperatureCelsius: dispatchTemp,
                notes: notes.trim() || undefined,
                sessionIds: selectedSessionIds,
            })
            message.success(`Đã lập biên bản đóng thùng vận chuyển ${res.handoverCode} (${res.totalBags} túi)!`)
            setSelectedSessionIds([])
            setBoxCode('')
            setNotes('')
        } catch (err) {
            message.error(parseApiError(err).message)
        }
    }

    const handleConfirmReceive = async () => {
        if (!receiveTarget || receiveTemp === null) return
        try {
            const res = await receiveM.mutateAsync({
                handoverId: receiveTarget.transportHandoverId,
                body: {
                    receivedTemperatureCelsius: receiveTemp,
                    notes: receiveNotes.trim() || undefined,
                },
            })
            message.success(`BBNK đã xác nhận tiếp nhận thùng ${res.handoverCode}.`)
            setReceiveTarget(null)
            setReceiveNotes('')
        } catch (err) {
            message.error(parseApiError(err).message)
        }
    }

    return (
        <div style={{ display: 'grid', gap: 16 }}>
            <SectionCard
                title="Đóng thùng & Lập biên bản bàn giao vận chuyển"
                subtitle="Chọn các túi máu vừa thu gom xong, chọn chế độ nhiệt độ (2–6°C thường hoặc 20–24°C dự kiến tách tiểu cầu) và ghi nhận nhiệt độ xuất điểm hiến."
                extra={
                    <Button
                        size="small"
                        icon={<ReloadOutlined spin={eligibleQuery.isFetching || handoversQuery.isFetching} />}
                        onClick={() => {
                            void eligibleQuery.refetch()
                            void handoversQuery.refetch()
                        }}
                    >
                        Làm mới
                    </Button>
                }
            >
                <div style={{ display: 'grid', gap: 14 }}>
                    <Table<EligibleTransportSession>
                        size="small"
                        rowKey="sessionId"
                        loading={eligibleQuery.isLoading}
                        dataSource={eligible}
                        pagination={{ pageSize: 8 }}
                        locale={{
                            emptyText: (
                                <Empty
                                    image={Empty.PRESENTED_IMAGE_SIMPLE}
                                    description="Không có túi máu mới thu gom nào chờ đóng thùng vận chuyển."
                                />
                            ),
                        }}
                        rowSelection={
                            canDispatch
                                ? {
                                      selectedRowKeys: selectedSessionIds,
                                      onChange: (keys) => setSelectedSessionIds(keys.map(String)),
                                  }
                                : undefined
                        }
                        columns={[
                            {
                                title: 'Mã túi máu',
                                dataIndex: 'bagBarcode',
                                render: (v: string) => <code style={{ fontWeight: 700 }}>{v}</code>,
                            },
                            { title: 'Người hiến', dataIndex: 'donorName' },
                            {
                                title: 'Nhóm máu',
                                dataIndex: 'bloodGroup',
                                width: 95,
                                render: (v: string) => <BloodGroupTag value={v} size="sm" />,
                            },
                            {
                                title: 'Thể tích',
                                dataIndex: 'volumeMl',
                                width: 100,
                                render: (v: number) => formatMl(v),
                            },
                            {
                                title: 'Lô túi',
                                dataIndex: 'bagLotNumber',
                                render: (v?: string | null) => v || '—',
                            },
                            {
                                title: 'Cảnh báo',
                                key: 'warn',
                                render: (_, r) =>
                                    r.isSlowCollectionWarning ? (
                                        <Tag color="warning">Lấy chậm &gt; 12p</Tag>
                                    ) : (
                                        <Tag color="success">Đạt chuẩn</Tag>
                                    ),
                            },
                            {
                                title: 'Hoàn tất lúc',
                                dataIndex: 'completedAt',
                                width: 155,
                                render: (v?: string | null) => fmtDateTime(v),
                            },
                        ]}
                    />

                    {canDispatch && eligible.length > 0 && (
                        <div
                            style={{
                                display: 'grid',
                                gap: 12,
                                padding: 14,
                                borderRadius: 10,
                                border: '1px solid var(--c-border)',
                                background: 'var(--c-surface-muted)',
                            }}
                        >
                            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(3, minmax(0, 1fr))', gap: 12 }}>
                                <div>
                                    <label style={{ display: 'block', fontSize: 13, fontWeight: 600, marginBottom: 4 }}>
                                        Mã thùng vận chuyển *
                                    </label>
                                    <Input
                                        value={boxCode}
                                        maxLength={50}
                                        placeholder="VD: THUNG-LANH-01"
                                        onChange={(e) => setBoxCode(e.target.value)}
                                    />
                                </div>
                                <div>
                                    <label style={{ display: 'block', fontSize: 13, fontWeight: 600, marginBottom: 4 }}>
                                        Chế độ nhiệt độ vận chuyển *
                                    </label>
                                    <Radio.Group
                                        value={tempMode}
                                        onChange={(e) => {
                                            const mode = e.target.value as TransportTemperatureMode
                                            setTempMode(mode)
                                            setDispatchTemp(mode === 'COLD_2_TO_6' ? 4.0 : 22.0)
                                        }}
                                        options={[
                                            { label: 'Lạnh 2–6°C (Thường)', value: 'COLD_2_TO_6' },
                                            { label: '20–24°C (Tách tiểu cầu)', value: 'AMBIENT_20_TO_24_PLT' },
                                        ]}
                                    />
                                </div>
                                <div>
                                    <label style={{ display: 'block', fontSize: 13, fontWeight: 600, marginBottom: 4 }}>
                                        Nhiệt độ lúc đóng thùng (°C) *
                                    </label>
                                    <InputNumber
                                        style={{ width: '100%' }}
                                        step={0.5}
                                        addonAfter="°C"
                                        value={dispatchTemp}
                                        onChange={(v) => setDispatchTemp(typeof v === 'number' ? v : null)}
                                    />
                                </div>
                            </div>

                            <Input
                                maxLength={500}
                                value={notes}
                                onChange={(e) => setNotes(e.target.value)}
                                placeholder="Ghi chú bàn giao vận chuyển (tên tài xế, giờ dự kiến tới BBNK...)..."
                            />

                            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8 }}>
                                <span style={{ fontSize: 13, color: 'var(--c-text-secondary)' }}>
                                    Đã chọn <strong>{selectedSessionIds.length} túi</strong> ({formatMl(selectedTotalMl)})
                                </span>
                                <Button
                                    type="primary"
                                    icon={<InboxOutlined />}
                                    loading={createM.isPending}
                                    disabled={selectedSessionIds.length === 0}
                                    onClick={() => void handleCreate()}
                                >
                                    Đóng thùng &amp; Lập biên bản vận chuyển
                                </Button>
                            </div>
                        </div>
                    )}
                </div>
            </SectionCard>

            <SectionCard
                title="Lịch sử Biên bản vận chuyển về Ngân hàng máu"
                subtitle="Theo dõi các thùng máu đã đóng xuất từ điểm hiến và xác nhận tiếp nhận tại BBNK."
            >
                <Table<TransportHandover>
                    size="small"
                    rowKey="transportHandoverId"
                    loading={handoversQuery.isLoading}
                    dataSource={handovers}
                    pagination={{ pageSize: 8 }}
                    locale={{ emptyText: 'Chưa có biên bản vận chuyển nào.' }}
                    columns={[
                        {
                            title: 'Mã biên bản',
                            dataIndex: 'handoverCode',
                            render: (v: string) => <code style={{ fontWeight: 700 }}>{v}</code>,
                        },
                        { title: 'Mã thùng', dataIndex: 'boxCode' },
                        {
                            title: 'Chế độ & Nhiệt độ',
                            key: 'temp',
                            render: (_, r) => (
                                <div>
                                    <div>
                                        {r.temperatureMode === 'AMBIENT_20_TO_24_PLT'
                                            ? '20–24°C (Tách tiểu cầu)'
                                            : '2–6°C (Bảo quản lạnh)'}{' '}
                                        - Xuất: <strong>{r.dispatchedTemperatureCelsius}°C</strong>
                                    </div>
                                    {r.receivedTemperatureCelsius != null && (
                                        <div style={{ fontSize: 12, color: 'var(--c-success)' }}>
                                            BBNK nhận: <strong>{r.receivedTemperatureCelsius}°C</strong>
                                        </div>
                                    )}
                                </div>
                            ),
                        },
                        {
                            title: 'Số túi / Thể tích',
                            key: 'count',
                            render: (_, r) => (
                                <span>
                                    <strong>{r.totalBags} túi</strong> ({formatMl(r.totalVolumeMl)})
                                </span>
                            ),
                        },
                        {
                            title: 'Người giao / Lúc giao',
                            key: 'dispatched',
                            render: (_, r) => (
                                <div>
                                    <div>{r.dispatchedByName || '—'}</div>
                                    <div style={{ fontSize: 12, color: 'var(--c-text-muted)' }}>
                                        {fmtDateTime(r.dispatchedAt)}
                                    </div>
                                </div>
                            ),
                        },
                        {
                            title: 'Trạng thái',
                            dataIndex: 'status',
                            render: (st: TransportHandover['status']) => (
                                <StatusPill tone={st === 'RECEIVED' ? 'success' : 'warning'}>
                                    {st === 'RECEIVED' ? 'BBNK đã tiếp nhận' : 'Đang vận chuyển'}
                                </StatusPill>
                            ),
                        },
                        {
                            title: 'Thao tác',
                            key: 'act',
                            align: 'right',
                            render: (_, r) =>
                                r.status !== 'RECEIVED' && canReceiveAtBbnk ? (
                                    <Button
                                        size="small"
                                        type="primary"
                                        icon={<CheckCircleOutlined />}
                                        onClick={() => {
                                            setReceiveTarget(r)
                                            setReceiveTemp(
                                                r.temperatureMode === 'AMBIENT_20_TO_24_PLT' ? 22.0 : 4.5,
                                            )
                                            setReceiveNotes('')
                                        }}
                                    >
                                        BBNK nhận thùng
                                    </Button>
                                ) : (
                                    <span style={{ fontSize: 12, color: 'var(--c-text-muted)' }}>
                                        {r.receivedByName ? `Nhận: ${r.receivedByName}` : '—'}
                                    </span>
                                ),
                        },
                    ]}
                />
            </SectionCard>

            <Modal
                open={receiveTarget !== null}
                title={receiveTarget ? `BBNK xác nhận tiếp nhận thùng ${receiveTarget.handoverCode}` : ''}
                okText="Xác nhận nhận thùng"
                cancelText="Đóng"
                style={{ top: 24, paddingBottom: 24 }}
                okButtonProps={{ loading: receiveM.isPending, disabled: receiveTemp === null }}
                onCancel={() => setReceiveTarget(null)}
                onOk={() => void handleConfirmReceive()}
                destroyOnHidden
            >
                {receiveTarget && (
                    <div style={{ display: 'grid', gap: 12 }}>
                        <Alert
                            type="info"
                            showIcon
                            title={`Thùng ${receiveTarget.boxCode} - ${receiveTarget.totalBags} túi (${formatMl(receiveTarget.totalVolumeMl)})`}
                            description={
                                receiveTarget.temperatureMode === 'AMBIENT_20_TO_24_PLT'
                                    ? 'Dải nhiệt độ tiếp nhận hợp lệ: 20.0°C – 24.0°C (tách tiểu cầu).'
                                    : 'Dải nhiệt độ tiếp nhận hợp lệ: 2.0°C – 10.0°C (vận chuyển máu toàn phần).'
                            }
                        />
                        <div>
                            <label style={{ display: 'block', fontSize: 13, fontWeight: 600, marginBottom: 4 }}>
                                Nhiệt độ đo lúc tiếp nhận (°C) *
                            </label>
                            <InputNumber
                                style={{ width: '100%' }}
                                step={0.5}
                                addonAfter="°C"
                                value={receiveTemp}
                                onChange={(v) => setReceiveTemp(typeof v === 'number' ? v : null)}
                            />
                        </div>
                        <Input.TextArea
                            rows={2}
                            maxLength={500}
                            value={receiveNotes}
                            onChange={(e) => setReceiveNotes(e.target.value)}
                            placeholder="Ghi chú tình trạng thùng khi tiếp nhận..."
                        />
                    </div>
                )}
            </Modal>
        </div>
    )
}
