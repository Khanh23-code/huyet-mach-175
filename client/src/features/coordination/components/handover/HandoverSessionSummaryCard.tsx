import { Alert } from 'antd'
import { ClockCircleOutlined } from '@ant-design/icons'
import { getStatusMeta, getStatusTone } from '@/features/clinical/format'
import { BarcodeSvg, BloodGroupTag, StatusPill, UrgencyTag } from '@/shared/components'
import { formatCountdown, formatDateTime } from '@/shared/formatters/date'
import { formatMl } from '@/shared/utils/volumePolicy'
import type { HandoverSessionDto } from '../../types'

interface HandoverSessionSummaryCardProps {
    session: HandoverSessionDto
    remainingSeconds: number
}

export default function HandoverSessionSummaryCard({
    session,
    remainingSeconds,
}: HandoverSessionSummaryCardProps) {
    const code = session.batchCode || session.sessionCode
    const totalVolumeMl =
        session.totalVolumeMl ?? session.items.reduce((sum, i) => sum + i.volumeMl, 0)
    const scannedVolumeMl =
        session.scannedVolumeMl ??
        session.items.filter((i) => i.isScannedAtDispatch).reduce((sum, i) => sum + i.volumeMl, 0)

    return (
        <>
            {session.isExcessVolumeDispatchWarning && session.excessVolumeDispatchWarning && (
                <Alert
                    type="warning"
                    showIcon
                    message="Cảnh báo thể tích xuất lô vượt yêu cầu"
                    description={session.excessVolumeDispatchWarning}
                />
            )}

            {session.status === 'PREPARING' && (
                <Alert
                    type="info"
                    showIcon
                    message={`Đang đóng gói lô ${session.batchCode} (${session.scannedItemsCount}/${session.totalItemsCount} túi đã quét)`}
                    description="Quét liên tiếp barcode từng túi máu trong danh sách bên dưới. Khi đủ số lượng, bấm 'Chốt xuất kho & Tạo mã lô' để khóa lô và sinh mã barcode lô."
                />
            )}

            {session.status === 'DISPATCHED' && (
                <Alert
                    type="warning"
                    showIcon
                    icon={<ClockCircleOutlined />}
                    message={`Lô ${session.batchCode} đã chốt xuất kho — Chờ Lâm sàng quét nhận (${remainingSeconds > 0 ? `còn ${formatCountdown(remainingSeconds)}` : 'đang chờ xác nhận'})`}
                    description="In phiếu mã vạch lô dán lên thùng lạnh. Điều dưỡng khoa lâm sàng chỉ cần quét mã lô 1 lần để nhận toàn bộ túi."
                />
            )}

            {session.status === 'RECEIVED' && (
                <Alert
                    type="success"
                    showIcon
                    message={`Lô ${session.batchCode} đã bàn giao thành công`}
                    description={`Lâm sàng (${session.confirmedByName || 'Điều dưỡng'}) đã quét mã lô xác nhận nhận đủ ${session.items.length} túi lúc ${formatDateTime(session.confirmedAt)}.`}
                />
            )}

            {(session.status === 'CANCELLED' || session.status === 'EXPIRED') && (
                <Alert
                    type="error"
                    showIcon
                    message={
                        session.status === 'EXPIRED'
                            ? `Lô ${session.batchCode} đã quá thời gian chờ`
                            : `Lô ${session.batchCode} đã hủy`
                    }
                    description={
                        session.cancelReason ||
                        'Toàn bộ túi máu giữ nguyên trạng thái giữ chỗ để mở lại lô mới.'
                    }
                />
            )}

            <div className="handover-detail-box">
                <div className="handover-detail-box__header">
                    <div>
                        <div className="handover-detail-box__eyebrow">Mã Lô &amp; Phiếu yêu cầu</div>
                        <div className="handover-detail-box__code">
                            {code} - {session.requestCode}
                        </div>
                    </div>
                    <div style={{ display: 'flex', alignItems: 'center', gap: 12 }}>
                        {session.status !== 'PREPARING' && (
                            <div style={{ width: 200 }}>
                                <BarcodeSvg value={code} height={46} />
                            </div>
                        )}
                        <StatusPill tone={getStatusTone(session.requestStatus)}>
                            {getStatusMeta(session.requestStatus).label}
                        </StatusPill>
                    </div>
                </div>

                <div className="handover-detail-grid">
                    <div className="handover-kv">
                        <span>Người bệnh</span>
                        <strong>{session.patientName} ({session.patientCode})</strong>
                    </div>
                    <div className="handover-kv">
                        <span>Khoa / Bác sĩ</span>
                        <strong>
                            {session.departmentName || '—'} - {session.doctorName || '—'}
                        </strong>
                    </div>
                    <div className="handover-kv">
                        <span>Nhóm máu bệnh nhân</span>
                        <strong><BloodGroupTag value={session.patientBloodType} size="sm" /></strong>
                    </div>
                    <div className="handover-kv">
                        <span>Mức ưu tiên</span>
                        <strong><UrgencyTag level={session.urgencyLevel} /></strong>
                    </div>
                    <div className="handover-kv">
                        <span>Tiến độ quét túi / Thể tích</span>
                        <strong>
                            {session.scannedItemsCount} / {session.totalItemsCount} túi ({formatMl(scannedVolumeMl)} / {formatMl(totalVolumeMl)})
                        </strong>
                    </div>
                    <div className="handover-kv">
                        <span>Thời điểm xuất kho</span>
                        <strong>
                            {session.dispatchedAt ? formatDateTime(session.dispatchedAt) : 'Chưa chốt xuất'}
                        </strong>
                    </div>
                </div>
            </div>
        </>
    )
}
