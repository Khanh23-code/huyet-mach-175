import { useState } from 'react'
import { App, Button, DatePicker, Form, Input, Modal, Select, Switch, Table } from 'antd'
import { PlusOutlined } from '@ant-design/icons'
import dayjs from 'dayjs'
import { parseApiError } from '@/services/apiError'
import { fmtDate } from '@/shared/formatters/date'
import { StatusPill } from '@/shared/components'
import { useBagLots, useCreateBagLot, useToggleBagLotStatus } from '../hooks'
import type { AnticoagulantType, BagLot, BagType } from '../types'

interface Props {
    open: boolean
    canEdit: boolean
    onClose: () => void
}

const BAG_TYPE_LABEL: Record<BagType, string> = {
    SINGLE: 'Túi đơn',
    DOUBLE: 'Túi đôi',
    TRIPLE: 'Túi ba',
    QUADRUPLE: 'Túi tư',
}

const ANTICOAG_LABEL: Record<AnticoagulantType, string> = {
    CPD: 'CPD (Máu toàn phần 21 ngày)',
    CPDA_1: 'CPDA-1 (Máu toàn phần 35 ngày)',
    CPD_SAGM: 'CPD + SAGM (Máu toàn phần 35 ngày / Khối hồng cầu 42 ngày)',
}

export default function BagLotsModal({ open, canEdit, onClose }: Props) {
    const { message } = App.useApp()
    const [form] = Form.useForm()
    const [showForm, setShowForm] = useState(false)

    const { data: lots = [], isLoading } = useBagLots({ includeExpired: true })
    const createM = useCreateBagLot()
    const toggleM = useToggleBagLotStatus()

    const handleCreate = async () => {
        try {
            const values = await form.validateFields()
            await createM.mutateAsync({
                lotNumber: values.lotNumber.trim(),
                bagType: values.bagType,
                anticoagulantType: values.anticoagulantType,
                expiryDate: values.expiryDate.format('YYYY-MM-DD'),
                manufacturer: values.manufacturer.trim(),
                notes: values.notes?.trim() || undefined,
            })
            message.success('Đã khai báo lô túi lấy máu mới.')
            form.resetFields()
            setShowForm(false)
        } catch (err) {
            if (err && typeof err === 'object' && 'errorFields' in err) return
            message.error(parseApiError(err).message)
        }
    }

    const handleToggle = async (lot: BagLot, nextActive: boolean) => {
        try {
            await toggleM.mutateAsync({ bagLotId: lot.bagLotId, isActive: nextActive })
            message.success(nextActive ? `Đã kích hoạt lô ${lot.lotNumber}` : `Đã tạm ngưng lô ${lot.lotNumber}`)
        } catch (err) {
            message.error(parseApiError(err).message)
        }
    }

    return (
        <Modal
            title="Quản lý Lô túi lấy máu"
            open={open}
            onCancel={onClose}
            footer={null}
            width={920}
            style={{ top: 24, paddingBottom: 24 }}
            destroyOnHidden
        >
            <div style={{ display: 'grid', gap: 16 }}>
                {canEdit && (
                    <div style={{ display: 'flex', justifyContent: 'flex-end' }}>
                        <Button
                            type={showForm ? 'default' : 'primary'}
                            icon={<PlusOutlined />}
                            onClick={() => setShowForm((s) => !s)}
                        >
                            {showForm ? 'Đóng form khai báo' : 'Khai báo lô túi mới'}
                        </Button>
                    </div>
                )}

                {canEdit && showForm && (
                    <Form
                        form={form}
                        layout="vertical"
                        initialValues={{
                            bagType: 'TRIPLE',
                            anticoagulantType: 'CPDA_1',
                            expiryDate: dayjs().add(12, 'month'),
                        }}
                        style={{
                            padding: 14,
                            borderRadius: 10,
                            border: '1px solid var(--c-border)',
                            background: 'var(--c-surface-muted)',
                        }}
                    >
                        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(3, minmax(0, 1fr))', gap: 12 }}>
                            <Form.Item
                                name="lotNumber"
                                label="Số lô túi"
                                rules={[{ required: true, message: 'Nhập số lô túi' }]}
                            >
                                <Input placeholder="VD: LOT-CPDA1-2026D" maxLength={50} />
                            </Form.Item>
                            <Form.Item
                                name="bagType"
                                label="Loại túi"
                                rules={[{ required: true, message: 'Chọn loại túi' }]}
                            >
                                <Select
                                    options={(Object.keys(BAG_TYPE_LABEL) as BagType[]).map((k) => ({
                                        label: BAG_TYPE_LABEL[k],
                                        value: k,
                                    }))}
                                />
                            </Form.Item>
                            <Form.Item
                                name="anticoagulantType"
                                label="Chất chống đông"
                                rules={[{ required: true, message: 'Chọn chất chống đông' }]}
                            >
                                <Select
                                    options={(Object.keys(ANTICOAG_LABEL) as AnticoagulantType[]).map((k) => ({
                                        label: ANTICOAG_LABEL[k],
                                        value: k,
                                    }))}
                                />
                            </Form.Item>
                            <Form.Item
                                name="manufacturer"
                                label="Hãng sản xuất"
                                rules={[{ required: true, message: 'Nhập hãng sản xuất' }]}
                            >
                                <Input placeholder="VD: Terumo BCT / Fresenius Kabi" maxLength={150} />
                            </Form.Item>
                            <Form.Item
                                name="expiryDate"
                                label="Hạn sử dụng lô vỏ túi"
                                rules={[{ required: true, message: 'Chọn hạn sử dụng' }]}
                            >
                                <DatePicker
                                    style={{ width: '100%' }}
                                    format="DD/MM/YYYY"
                                    disabledDate={(d) => d.isBefore(dayjs().add(1, 'day').startOf('day'))}
                                />
                            </Form.Item>
                            <Form.Item name="notes" label="Ghi chú">
                                <Input placeholder="Ghi chú thêm (nếu có)" maxLength={500} />
                            </Form.Item>
                        </div>
                        <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
                            <Button onClick={() => setShowForm(false)}>Hủy</Button>
                            <Button type="primary" loading={createM.isPending} onClick={() => void handleCreate()}>
                                Lưu lô túi
                            </Button>
                        </div>
                    </Form>
                )}

                <Table<BagLot>
                    size="small"
                    rowKey="bagLotId"
                    loading={isLoading}
                    dataSource={lots}
                    pagination={{ pageSize: 8 }}
                    scroll={{ x: 780 }}
                    columns={[
                        {
                            title: 'Số lô',
                            dataIndex: 'lotNumber',
                            render: (v: string) => <code style={{ fontWeight: 700 }}>{v}</code>,
                        },
                        {
                            title: 'Loại túi',
                            dataIndex: 'bagType',
                            render: (v: BagType) => BAG_TYPE_LABEL[v] ?? v,
                        },
                        {
                            title: 'Chất chống đông',
                            dataIndex: 'anticoagulantType',
                            render: (v: AnticoagulantType, r) => (
                                <span>
                                    <strong>{v.replace('_', '-')}</strong> (Máu toàn phần {r.wholeBloodLifeDays} ngày)
                                </span>
                            ),
                        },
                        { title: 'Hãng SX', dataIndex: 'manufacturer' },
                        {
                            title: 'Hạn dùng lô',
                            dataIndex: 'expiryDate',
                            render: (v: string, r) => (
                                <span style={{ color: r.isExpired ? 'var(--c-danger)' : undefined }}>
                                    {fmtDate(v)} {r.isExpired ? '(Hết hạn)' : ''}
                                </span>
                            ),
                        },
                        { title: 'Đã dùng', dataIndex: 'usedBagCount', width: 80, align: 'center' },
                        {
                            title: 'Trạng thái',
                            key: 'active',
                            width: 130,
                            render: (_, r) =>
                                canEdit ? (
                                    <Switch
                                        size="small"
                                        checked={r.isActive}
                                        loading={toggleM.isPending}
                                        onChange={(checked) => void handleToggle(r, checked)}
                                        checkedChildren="Đang dùng"
                                        unCheckedChildren="Tạm ngưng"
                                    />
                                ) : (
                                    <StatusPill tone={r.isActive ? 'success' : 'neutral'} dot={false}>
                                        {r.isActive ? 'Đang dùng' : 'Tạm ngưng'}
                                    </StatusPill>
                                ),
                        },
                    ]}
                />
            </div>
        </Modal>
    )
}
