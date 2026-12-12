import React, { useState } from 'react'
import { Alert, Button, Form, Input, InputNumber, Modal, Table } from 'antd'
import { CheckCircleOutlined, ScanOutlined } from '@ant-design/icons'
import { BarcodeSvg, BloodGroupTag, StatusPill } from '@/shared/components'
import { useConfirmReceiveHandoverBatch } from '../hooks'
import type { HandoverSessionDto, HandoverSessionItemDto } from '../types'
import { formatDateTime } from '@/shared/formatters/date'
import './ScanHandoverModal.css'

interface ScanHandoverModalProps {
    open: boolean
    onClose: () => void
    targetSession?: HandoverSessionDto | null
}

export const ScanHandoverModal: React.FC<ScanHandoverModalProps> = ({
    open,
    onClose,
    targetSession,
}) => {
    const [expectedPatientCode, setExpectedPatientCode] = useState('')
    const [confirmedBagCount, setConfirmedBagCount] = useState<number | null>(null)
    const confirmReceiveMutation = useConfirmReceiveHandoverBatch()

    const handleSubmit = async () => {
        if (!targetSession || confirmedBagCount === null) return
        const batchCode = targetSession.batchCode || targetSession.sessionCode

        try {
            await confirmReceiveMutation.mutateAsync({
                batchCode,
                data: {
                    confirmedBagCount,
                    expectedPatientCode: !targetSession.isOwnRequest ? expectedPatientCode.trim() : undefined,
                },
            })
            setExpectedPatientCode('')
            setConfirmedBagCount(null)
            onClose()
        } catch {
            // Handled in hook onError
        }
    }

    return (
        <Modal
            open={open}
            onCancel={onClose}
            footer={null}
            width={620}
            centered
            destroyOnClose
            className="scan-handover-modal"
        >
            <div className="scan-modal__header">
                <div className="scan-modal__icon">
                    <ScanOutlined />
                </div>
                <div>
                    <h3 className="scan-modal__title">Xác nhận nhận Lô túi máu</h3>
                    <p className="scan-modal__subtitle">
                        Kiểm đếm danh sách túi máu bên trong lô từ Ngân hàng máu và xác nhận tiếp nhận cả lô chỉ với 1 thao tác.
                    </p>
                </div>
            </div>

            {targetSession ? (
                <div style={{ display: 'grid', gap: 14 }}>
                    <div className="scan-modal__bag-info">
                        <div className="scan-modal__bag-row">
                            <span>Mã Lô (Barcode)</span>
                            <strong style={{ color: 'var(--c-primary)', fontFamily: 'var(--font-mono)', fontSize: 15 }}>
                                {targetSession.batchCode || targetSession.sessionCode}
                            </strong>
                        </div>
                        <div className="scan-modal__bag-row">
                            <span>Người bệnh</span>
                            <strong>{targetSession.patientName} ({targetSession.patientCode})</strong>
                        </div>
                        <div className="scan-modal__bag-row">
                            <span>Tổng số túi trong lô</span>
                            <strong>{targetSession.totalItemsCount || targetSession.items.length} túi máu</strong>
                        </div>
                        <div className="scan-modal__bag-row">
                            <span>Nhóm máu người bệnh</span>
                            <BloodGroupTag value={targetSession.patientBloodType} size="sm" />
                        </div>
                        <div className="scan-modal__bag-row">
                            <span>Bác sĩ lập phiếu</span>
                            <span style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}>
                                <span>{targetSession.doctorName || 'Bác sĩ điều trị'}</span>
                                <StatusPill tone={targetSession.isOwnRequest ? 'success' : 'warning'} dot={false}>
                                    {targetSession.isOwnRequest ? 'Phiếu của bạn' : 'Nhận hộ trong khoa'}
                                </StatusPill>
                            </span>
                        </div>
                        <div className="scan-modal__bag-row">
                            <span>Thời gian xuất kho</span>
                            <span>{formatDateTime(targetSession.dispatchedAt || targetSession.createdAt)}</span>
                        </div>
                    </div>

                    <div style={{ display: 'flex', justifyContent: 'center' }}>
                        <div style={{ width: 220 }}>
                            <BarcodeSvg value={targetSession.batchCode || targetSession.sessionCode} height={46} />
                        </div>
                    </div>

                    <Table<HandoverSessionItemDto>
                        size="small"
                        rowKey="allocationId"
                        pagination={false}
                        dataSource={targetSession.items}
                        columns={[
                            {
                                title: 'Mã túi máu',
                                dataIndex: 'barcode',
                                render: (v: string) => <span className="text-mono" style={{ fontWeight: 700 }}>{v}</span>,
                            },
                            {
                                title: 'Nhóm',
                                dataIndex: 'bloodType',
                                align: 'center',
                                render: (bt: string) => <BloodGroupTag value={bt} size="sm" />,
                            },
                            {
                                title: 'Chế phẩm',
                                render: (_, r) => `${r.componentName} (${r.volumeMl} ml)`,
                            },
                        ]}
                    />
                </div>
            ) : (
                <Alert
                    type="info"
                    message="Vui lòng chọn hoặc quét mã lô bàn giao cần nhận."
                    showIcon
                    style={{ marginBottom: 16 }}
                />
            )}

            {!targetSession?.isOwnRequest && targetSession && (
                <Alert
                    type="warning"
                    message="Lưu ý nhận hộ trong khoa"
                    description="Bạn đang nhận lô túi máu của bác sĩ khác lập trong khoa. Bắt buộc đối soát mã người bệnh chính xác."
                    showIcon
                    style={{ margin: '14px 0' }}
                />
            )}

            <Form layout="vertical" style={{ marginTop: 12 }}>
                {targetSession && (
                    <Form.Item label="Số lượng túi máu vật lý kiểm đếm được" required>
                        <InputNumber
                            min={1}
                            precision={0}
                            style={{ width: '100%' }}
                            placeholder="Nhập số lượng túi bạn đếm được tại quầy..."
                            value={confirmedBagCount}
                            onChange={(val) => setConfirmedBagCount(typeof val === 'number' ? val : null)}
                            size="large"
                        />
                    </Form.Item>
                )}

                {!targetSession?.isOwnRequest && targetSession && (
                    <Form.Item label="Mã người bệnh đối soát (Expected Patient Code)" required>
                        <Input
                            placeholder="Nhập hoặc quét mã hồ sơ người bệnh..."
                            value={expectedPatientCode}
                            onChange={(e) => setExpectedPatientCode(e.target.value)}
                            size="large"
                        />
                    </Form.Item>
                )}

                <div className="scan-modal__footer">
                    <Button onClick={onClose} disabled={confirmReceiveMutation.isPending}>
                        Hủy
                    </Button>
                    <Button
                        type="primary"
                        loading={confirmReceiveMutation.isPending}
                        icon={<CheckCircleOutlined />}
                        onClick={() => void handleSubmit()}
                        disabled={
                            !targetSession ||
                            confirmedBagCount === null ||
                            confirmedBagCount <= 0 ||
                            (!targetSession.isOwnRequest && !expectedPatientCode.trim())
                        }
                        className="scan-modal__submit-btn"
                    >
                        Xác nhận đã nhận đủ lô ({targetSession?.items.length ?? 0} túi)
                    </Button>
                </div>
            </Form>
        </Modal>
    )
}
