import { Button, Modal, Table } from 'antd'
import { PrinterOutlined } from '@ant-design/icons'
import { BarcodeSvg, BloodGroupTag } from '@/shared/components'
import { formatDateTime } from '@/shared/formatters/date'
import type { HandoverSessionDto, HandoverSessionItemDto } from '../../types'
import { printHandoverBatchSlip } from './handoverConstants'

interface BatchSlipModalProps {
    batch: HandoverSessionDto | null
    onClose: () => void
}

export default function BatchSlipModal({ batch, onClose }: BatchSlipModalProps) {
    const batchCode = batch?.batchCode || batch?.sessionCode || ''

    return (
        <Modal
            title={`Phiếu giao nhận Lô máu ${batchCode}`}
            open={Boolean(batch)}
            width={680}
            onCancel={onClose}
            footer={[
                <Button key="close" onClick={onClose}>
                    Đóng
                </Button>,
                <Button
                    key="print"
                    type="primary"
                    icon={<PrinterOutlined />}
                    onClick={() => batch && printHandoverBatchSlip(batch)}
                >
                    In phiếu giao nhận
                </Button>,
            ]}
        >
            {batch && (
                <div style={{ display: 'grid', gap: 16 }}>
                    <div style={{ textAlign: 'center', padding: 16, border: '1px dashed var(--c-border)', borderRadius: 10 }}>
                        <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)', marginBottom: 6 }}>
                            MÃ BARCODE LÔ CẤP PHÁT (DÁN LÊN THÙNG LẠNH)
                        </div>
                        <div style={{ maxWidth: 320, margin: '0 auto' }}>
                            <BarcodeSvg value={batchCode} height={70} />
                        </div>
                        <div className="handover-code-mono" style={{ fontSize: 18, marginTop: 6 }}>
                            {batchCode}
                        </div>
                    </div>

                    <div className="handover-detail-grid">
                        <div className="handover-kv">
                            <span>Phiếu yêu cầu</span>
                            <strong>{batch.requestCode}</strong>
                        </div>
                        <div className="handover-kv">
                            <span>Người bệnh</span>
                            <strong>
                                {batch.patientName} ({batch.patientCode})
                            </strong>
                        </div>
                        <div className="handover-kv">
                            <span>Khoa / Bác sĩ</span>
                            <strong>
                                {batch.departmentName || '—'} - {batch.doctorName || '—'}
                            </strong>
                        </div>
                        <div className="handover-kv">
                            <span>Thời điểm chốt xuất</span>
                            <strong>{formatDateTime(batch.dispatchedAt || batch.createdAt)}</strong>
                        </div>
                    </div>

                    <Table<HandoverSessionItemDto>
                        size="small"
                        rowKey="allocationId"
                        pagination={false}
                        dataSource={batch.items}
                        columns={[
                            {
                                title: 'MÃ TÚI',
                                dataIndex: 'barcode',
                                render: (val: string) => <span className="handover-code-mono">{val}</span>,
                            },
                            {
                                title: 'NHÓM',
                                dataIndex: 'bloodType',
                                align: 'center',
                                render: (bt: string) => <BloodGroupTag value={bt} size="sm" />,
                            },
                            {
                                title: 'CHẾ PHẨM',
                                render: (_, r) => `${r.componentName} (${r.volumeMl} ml)`,
                            },
                            {
                                title: 'HSD',
                                dataIndex: 'expiredAt',
                                render: (v: string) => formatDateTime(v),
                            },
                        ]}
                    />
                </div>
            )}
        </Modal>
    )
}
