import { Alert } from 'antd'
import type { BagScan } from '@/features/inventory/stockTypes'
import { BloodGroupTag, StatusPill } from '@/shared/components'
import { formatDateTime } from '@/shared/formatters/date'
import type { ReservedHandoverRequestDto } from '../../types'

interface HandoverBagPreviewCardProps {
    bag: BagScan
    matchedReservedRequest: ReservedHandoverRequestDto | null
}

export default function HandoverBagPreviewCard({
    bag,
    matchedReservedRequest,
}: HandoverBagPreviewCardProps) {
    return (
        <>
            <div className="handover-bag-banner">
                <div className="handover-bag-banner__left">
                    <BloodGroupTag value={bag.bloodGroup} size="lg" />
                    <div>
                        <div className="handover-bag-banner__label">Túi máu đang xem</div>
                        <div className="handover-bag-banner__code">{bag.barcode}</div>
                        <div className="handover-bag-banner__meta">
                            {bag.componentType} - {bag.volumeMl} ml - Hạn {formatDateTime(bag.expiredAt)}
                        </div>
                    </div>
                </div>
                <StatusPill tone={bag.currentStatus === 'RESERVED' ? 'primary' : 'warning'}>
                    {bag.currentStatusLabel}
                </StatusPill>
            </div>

            {matchedReservedRequest ? (
                <Alert
                    type="info"
                    showIcon
                    message={`Túi thuộc đơn yêu cầu ${matchedReservedRequest.requestCode} (${matchedReservedRequest.patientName})`}
                    description={`Đơn có ${matchedReservedRequest.totalReservedBags} túi đang giữ chỗ. Bấm 'Mở lô xuất kho cho phiếu này' để bắt đầu quét từng túi đóng thùng.`}
                />
            ) : (
                <Alert
                    type="warning"
                    showIcon
                    message="Túi máu chưa gắn với đơn giữ chỗ sẵn sàng mở lô"
                    description={`Trạng thái hiện tại: ${bag.currentStatusLabel} (${bag.currentStatus}).`}
                />
            )}
        </>
    )
}
