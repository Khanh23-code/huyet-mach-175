import { useEffect, useState } from 'react'
import { Alert, Drawer, Spin } from 'antd'
import { stockApi } from '@/features/inventory/stockApi'
import { BagStatusTag } from '@/features/inventory/components/StockBadges'
import type { BagScan } from '@/features/inventory/stockTypes'
import { parseApiError } from '@/services/apiError'
import { BarcodeSvg, BloodGroupTag, StatusPill } from '@/shared/components'
import { formatDateTime } from '@/shared/formatters/date'
import type { IssuedHandoverBagDto } from '../../types'

interface IssuedBagDetailDrawerProps {
    bag: IssuedHandoverBagDto | null
    onClose: () => void
}

export default function IssuedBagDetailDrawer({ bag, onClose }: IssuedBagDetailDrawerProps) {
    const [scanData, setScanData] = useState<BagScan | null>(null)
    const [loading, setLoading] = useState(false)
    const [error, setError] = useState<string | null>(null)

    useEffect(() => {
        if (!bag) {
            setScanData(null)
            setError(null)
            setLoading(false)
            return
        }

        let cancelled = false
        setLoading(true)
        setScanData(null)
        setError(null)

        stockApi
            .scan(bag.barcode)
            .then((data) => {
                if (!cancelled) {
                    setScanData(data)
                    setError(null)
                }
            })
            .catch((err) => {
                if (!cancelled) {
                    setError(parseApiError(err).message)
                }
            })
            .finally(() => {
                if (!cancelled) setLoading(false)
            })

        return () => {
            cancelled = true
        }
    }, [bag])

    return (
        <Drawer
            title={bag ? `Chi tiết bàn giao túi máu ${bag.barcode}` : 'Chi tiết bàn giao'}
            open={Boolean(bag)}
            width={620}
            onClose={onClose}
        >
            {bag && (
                <div style={{ display: 'grid', gap: 18 }}>
                    <div className="handover-bag-banner">
                        <div className="handover-bag-banner__left">
                            <BloodGroupTag value={bag.bloodGroup} size="lg" />
                            <div>
                                <div className="handover-bag-banner__label">Mã túi máu</div>
                                <div className="handover-bag-banner__code">{bag.barcode}</div>
                                <div className="handover-bag-banner__meta">
                                    {bag.componentTypeName} ({bag.componentTypeCode}) - {bag.volumeMl} ml
                                </div>
                            </div>
                        </div>
                        <BagStatusTag
                            status={scanData?.currentStatus || bag.status}
                            label={scanData?.currentStatusLabel}
                        />
                    </div>

                    <div style={{ width: 200 }}>
                        <BarcodeSvg value={bag.barcode} height={44} />
                    </div>

                    <div className="handover-detail-box" style={{ padding: 16 }}>
                        <div className="handover-detail-box__eyebrow">Thông tin túi máu &amp; bàn giao</div>
                        <div className="handover-kv">
                            <span>Ngày lấy máu</span>
                            <strong>{formatDateTime(scanData?.collectedAt || bag.collectedAt)}</strong>
                        </div>
                        <div className="handover-kv">
                            <span>Hạn sử dụng</span>
                            <strong>{formatDateTime(scanData?.expiredAt || bag.expiredAt)}</strong>
                        </div>
                        <div className="handover-kv">
                            <span>Phiếu yêu cầu liên quan</span>
                            <strong>
                                <StatusPill tone="info" dot={false}>{bag.requestCode}</StatusPill>
                            </strong>
                        </div>
                        <div className="handover-kv">
                            <span>Người bệnh / Khoa</span>
                            <strong>
                                {bag.patientName} ({bag.patientCode})
                                {bag.departmentName ? ` · ${bag.departmentName}` : ''}
                            </strong>
                        </div>
                        <div className="handover-kv">
                            <span>Người xuất kho bàn giao</span>
                            <strong>{bag.issuedByName || '—'}</strong>
                        </div>
                        <div className="handover-kv">
                            <span>Thời gian xuất kho</span>
                            <strong>{bag.issuedAt ? formatDateTime(bag.issuedAt) : '—'}</strong>
                        </div>
                        {bag.receivedByName && (
                            <div className="handover-kv" style={{ borderBottom: 'none' }}>
                                <span>Người nhận tại Lâm sàng</span>
                                <strong>{bag.receivedByName}</strong>
                            </div>
                        )}
                    </div>

                    <div className="handover-detail-box" style={{ padding: 16 }}>
                        <div className="handover-detail-box__eyebrow">Vòng đời túi máu</div>
                        {loading ? (
                            <div style={{ padding: 24, textAlign: 'center' }}>
                                <Spin tip="Đang tải vòng đời túi máu..." />
                            </div>
                        ) : error ? (
                            <Alert type="error" showIcon message={error} />
                        ) : scanData ? (
                            <ul className="handover-timeline-list">
                                {scanData.timeline.map((step) => (
                                    <li
                                        key={step.step}
                                        className={`handover-timeline-item ${step.completed ? 'is-done' : ''}`}
                                    >
                                        <div className="handover-timeline-title">{step.label}</div>
                                        <div className="handover-timeline-meta">
                                            {step.timestamp ? formatDateTime(step.timestamp) : 'Chưa thực hiện'}
                                            {step.performedBy ? ` · ${step.performedBy}` : ''}
                                            {step.notes ? ` · ${step.notes}` : ''}
                                        </div>
                                    </li>
                                ))}
                            </ul>
                        ) : null}
                    </div>
                </div>
            )}
        </Drawer>
    )
}
