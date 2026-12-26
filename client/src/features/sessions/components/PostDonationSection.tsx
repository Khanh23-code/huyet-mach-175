import { useState } from 'react'
import { Alert, App, Button, Input, Modal, Radio } from 'antd'
import { CheckCircleOutlined, PrinterOutlined, SafetyCertificateOutlined } from '@ant-design/icons'
import { parseApiError } from '@/services/apiError'
import { fmtDateTime } from '@/shared/formatters/date'
import { fmtBlood } from '@/shared/formatters/medical'
import { SectionCard, StatusPill } from '@/shared/components'
import { useUpdatePostDonation } from '../hooks'
import type { PostDonationReactionSeverity, SessionDetail } from '../types'

interface Props {
    detail: SessionDetail
    canEdit: boolean
}

const REACTION_OPTIONS: Array<{ value: PostDonationReactionSeverity; label: string }> = [
    { value: 'NONE', label: 'Không có phản ứng' },
    { value: 'MILD', label: 'Nhẹ (choáng nhẹ / chóng mặt)' },
    { value: 'MODERATE', label: 'Trung bình (tụ máu / buồn nôn)' },
    { value: 'SEVERE', label: 'Nặng (ngất / cần xử trí y tế)' },
]

export default function PostDonationSection({ detail, canEdit }: Props) {
    const { message } = App.useApp()
    const updateM = useUpdatePostDonation()

    const [severity, setSeverity] = useState<PostDonationReactionSeverity>(
        detail.postDonationReactionSeverity ?? 'NONE',
    )
    const [reactionNote, setReactionNote] = useState(detail.postDonationReaction ?? '')
    const [certModalOpen, setCertModalOpen] = useState(false)

    const handleSave = async (opts: { confirmRestCompleted?: boolean; issueCertificate?: boolean }) => {
        try {
            await updateM.mutateAsync({
                sessionId: detail.sessionId,
                body: {
                    reactionSeverity: severity,
                    postDonationReaction: reactionNote.trim() || undefined,
                    confirmRestCompleted: opts.confirmRestCompleted ?? false,
                    issueCertificate: opts.issueCertificate ?? false,
                },
            })
            if (opts.issueCertificate) {
                message.success('Đã ghi nhận cấp Giấy chứng nhận hiến máu.')
                setCertModalOpen(true)
            } else if (opts.confirmRestCompleted) {
                message.success('Đã xác nhận người hiến nghỉ ngơi ổn định và rời khu nghỉ.')
            } else {
                message.success('Đã lưu ghi nhận theo dõi hậu hiến máu.')
            }
        } catch (err) {
            message.error(parseApiError(err).message)
        }
    }

    return (
        <SectionCard>
            <div style={{ display: 'grid', gap: 14 }}>
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8 }}>
                    <div>
                        <h3 className="ss-h" style={{ margin: 0 }}>
                            Theo dõi hậu hiến máu
                        </h3>
                        <div className="ss-muted">
                            Theo dõi tại khu nghỉ ngơi 10–15 phút, ghi nhận phản ứng bất lợi và cấp giấy chứng nhận hiến máu.
                        </div>
                    </div>
                    <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                        {detail.restConfirmedAt ? (
                            <StatusPill tone="success">
                                Đã rời khu nghỉ ({fmtDateTime(detail.restConfirmedAt)})
                            </StatusPill>
                        ) : (
                            <StatusPill tone="warning">Đang theo dõi tại khu nghỉ</StatusPill>
                        )}
                        {detail.certificateIssuedAt && (
                            <StatusPill tone="info" dot={false}>
                                Đã cấp giấy CN
                            </StatusPill>
                        )}
                    </div>
                </div>

                <div style={{ display: 'grid', gap: 8 }}>
                    <label style={{ fontSize: 13, fontWeight: 600 }}>Tình trạng / Phản ứng sau hiến</label>
                    <Radio.Group
                        disabled={!canEdit || updateM.isPending}
                        value={severity}
                        onChange={(e) => setSeverity(e.target.value)}
                        options={REACTION_OPTIONS}
                    />
                    <Input.TextArea
                        rows={2}
                        maxLength={500}
                        disabled={!canEdit || updateM.isPending}
                        value={reactionNote}
                        onChange={(e) => setReactionNote(e.target.value)}
                        placeholder="Ghi chú diễn biến, xử trí tại khu nghỉ ngơi (nếu có)..."
                    />
                </div>

                {detail.transportHandoverCode && (
                    <Alert
                        type="info"
                        showIcon
                        title={`Túi máu đã được đóng vào biên bản vận chuyển ${detail.transportHandoverCode}`}
                    />
                )}

                <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', justifyContent: 'flex-end' }}>
                    {canEdit && (
                        <>
                            <Button
                                loading={updateM.isPending}
                                onClick={() => void handleSave({})}
                            >
                                Lưu ghi nhận hậu hiến
                            </Button>
                            {!detail.restConfirmedAt && (
                                <Button
                                    type="primary"
                                    ghost
                                    icon={<CheckCircleOutlined />}
                                    loading={updateM.isPending}
                                    onClick={() => void handleSave({ confirmRestCompleted: true })}
                                >
                                    Xác nhận ổn định &amp; rời khu nghỉ
                                </Button>
                            )}
                        </>
                    )}
                    <Button
                        type="primary"
                        icon={<SafetyCertificateOutlined />}
                        loading={updateM.isPending}
                        onClick={() => {
                            if (canEdit && !detail.certificateIssuedAt) {
                                void handleSave({ issueCertificate: true })
                            } else {
                                setCertModalOpen(true)
                            }
                        }}
                    >
                        {detail.certificateIssuedAt ? 'Xem / In lại Giấy chứng nhận' : 'Cấp & In Giấy chứng nhận'}
                    </Button>
                </div>
            </div>

            <Modal
                open={certModalOpen}
                onCancel={() => setCertModalOpen(false)}
                title="Giấy chứng nhận Hiến máu Tình nguyện"
                width={640}
                style={{ top: 24, paddingBottom: 24 }}
                footer={[
                    <Button key="close" onClick={() => setCertModalOpen(false)}>
                        Đóng
                    </Button>,
                    <Button key="print" type="primary" icon={<PrinterOutlined />} onClick={() => window.print()}>
                        In giấy chứng nhận
                    </Button>,
                ]}
            >
                <div
                    style={{
                        border: '2px double #b91c1c',
                        borderRadius: 12,
                        padding: 24,
                        background: '#fffaf9',
                        textAlign: 'center',
                        display: 'grid',
                        gap: 12,
                    }}
                >
                    <div style={{ fontSize: 12, fontWeight: 700, letterSpacing: 1, color: '#7f1d1d' }}>
                        BỆNH VIỆN QUÂN Y 175 - TRUNG TÂM TRUYỀN MÁU
                    </div>
                    <h2 style={{ margin: 0, color: '#b91c1c', fontSize: 22 }}>
                        GIẤY CHỨNG NHẬN HIẾN MÁU TÌNH NGUYỆN
                    </h2>
                    <div style={{ fontSize: 14, color: '#374151' }}>
                        Chứng nhận Ông/Bà: <strong style={{ fontSize: 17 }}>{detail.donor.fullName}</strong>
                    </div>
                    <div style={{ fontSize: 13, color: '#4b5563' }}>
                        Số CCCD: <strong>{detail.donor.citizenId}</strong> - Mã người hiến:{' '}
                        <strong>{detail.donor.donorCode}</strong> - Nhóm máu:{' '}
                        <strong>{fmtBlood(detail.donor.bloodType, detail.donor.rhFactor)}</strong>
                    </div>
                    <div style={{ fontSize: 14, color: '#111827', padding: '8px 0' }}>
                        Đã hiến máu tình nguyện với thể tích{' '}
                        <strong>{detail.actualVolumeMl ?? detail.bloodBag?.volumeMl ?? 0} ml</strong> tại{' '}
                        <strong>{detail.campaignName || 'Bệnh viện Quân y 175'}</strong>
                    </div>
                    <div style={{ fontSize: 12, color: '#6b7280' }}>
                        Mã túi máu: <code>{detail.bloodBagBarcode || detail.bloodBag?.barcode || '—'}</code> - Ngày hiến:{' '}
                        {fmtDateTime(detail.completedAt)}
                    </div>
                </div>
            </Modal>
        </SectionCard>
    )
}
