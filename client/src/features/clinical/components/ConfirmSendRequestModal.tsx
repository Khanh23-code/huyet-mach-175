import React from 'react'
import { Modal, Button } from 'antd'
import { CheckOutlined } from '@ant-design/icons'
import { BloodGroupTag, UrgencyTag } from '@/shared/components'
import { formatMl } from '@/shared/utils/volumePolicy'
import type { UrgencyLevel } from '../types'
import './ConfirmSendRequestModal.css'

export interface ConfirmSendRequestItem {
    componentName: string
    volumeMl: number
}

export interface ConfirmSendRequestData {
    requestCode?: string
    patientName: string
    patientCode: string
    bloodGroup: string
    componentName: string
    totalVolumeMl: number
    items?: ConfirmSendRequestItem[]
    urgencyLevel: UrgencyLevel
    departmentName?: string
    doctorName?: string
}

interface ConfirmSendRequestModalProps {
    open: boolean
    loading?: boolean
    data: ConfirmSendRequestData | null
    onClose: () => void
    onConfirm: () => void
}

export const ConfirmSendRequestModal: React.FC<ConfirmSendRequestModalProps> = ({
    open,
    loading = false,
    data,
    onClose,
    onConfirm,
}) => {
    if (!data) return null

    return (
        <Modal
            open={open}
            onCancel={() => {
                if (!loading) onClose()
            }}
            closable={!loading}
            maskClosable={!loading}
            footer={null}
            width={580}
            className="confirm-request-modal"
            centered
            destroyOnClose
        >
            <div className="confirm-modal__alert-header">
                <div className="confirm-modal__icon-wrap">
                    <span className="confirm-modal__exclamation">!</span>
                </div>
                <div>
                    <h3 className="confirm-modal__title">Xác nhận gửi phiếu yêu cầu</h3>
                    <p className="confirm-modal__subtitle">
                        Sau khi gửi, phiếu sẽ được chuyển ngay đến bộ phận Ngân hàng máu để xử lý. Không thể chỉnh sửa sau khi gửi.
                    </p>
                </div>
            </div>

            <div className="confirm-modal__card">
                {data.requestCode && (
                    <div className="confirm-modal__row">
                        <span className="confirm-modal__label">Mã phiếu</span>
                        <span className="confirm-modal__value font-bold text-mono">{data.requestCode}</span>
                    </div>
                )}
                <div className="confirm-modal__row">
                    <span className="confirm-modal__label">Người bệnh</span>
                    <span className="confirm-modal__value font-bold">
                        {data.patientName} - {data.patientCode}
                    </span>
                </div>
                <div className="confirm-modal__row">
                    <span className="confirm-modal__label">Nhóm máu</span>
                    <span className="confirm-modal__value">
                        <BloodGroupTag value={data.bloodGroup} />
                    </span>
                </div>
                <div className="confirm-modal__row">
                    <span className="confirm-modal__label">Sản phẩm &amp; Thể tích</span>
                    <span className="confirm-modal__value font-bold">
                        {data.items && data.items.length > 0 ? (
                            <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'flex-end', gap: 4 }}>
                                {data.items.map((item, idx) => (
                                    <div key={`${item.componentName}-${idx}`}>
                                        {formatMl(item.volumeMl)} - {item.componentName}
                                    </div>
                                ))}
                            </div>
                        ) : (
                            `${formatMl(data.totalVolumeMl)} - ${data.componentName}`
                        )}
                    </span>
                </div>
                <div className="confirm-modal__row">
                    <span className="confirm-modal__label">Mức độ ưu tiên</span>
                    <span className="confirm-modal__value">
                        <UrgencyTag level={data.urgencyLevel} />
                    </span>
                </div>
                <div className="confirm-modal__row">
                    <span className="confirm-modal__label">Khoa yêu cầu</span>
                    <span className="confirm-modal__value">{data.departmentName || 'Khoa Điều trị'}</span>
                </div>
                <div className="confirm-modal__row">
                    <span className="confirm-modal__label">Bác sĩ chỉ định</span>
                    <span className="confirm-modal__value font-medium">{data.doctorName || 'Bác sĩ điều trị'}</span>
                </div>
            </div>

            <div className="confirm-modal__footer">
                <Button size="large" onClick={onClose} disabled={loading}>
                    Quay lại chỉnh sửa
                </Button>
                <Button
                    type="primary"
                    size="large"
                    loading={loading}
                    icon={<CheckOutlined />}
                    onClick={onConfirm}
                >
                    Xác nhận gửi phiếu
                </Button>
            </div>
        </Modal>
    )
}
