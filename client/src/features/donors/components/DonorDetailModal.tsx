import { Alert, Descriptions, Empty, Modal, Skeleton, Table } from 'antd'
import { STATUS_LABEL, STATUS_TONE, normalizeStatus } from '@/features/reception/format'
import { BloodGroupTag, StatusPill } from '@/shared/components'
import { useDonorDetail } from '../hooks'
import { SCREENING_LABEL, SESSION_LABEL } from '../format'
import { fmtDate } from '@/shared/formatters/date'
import { fmtBloodType } from '@/shared/formatters/medical'
import type { DonorHistoryItem } from '../types'

interface Props {
    donorId: string | null
    onClose: () => void
}

export default function DonorDetailModal({ donorId, onClose }: Props) {
    const { data: donor, isLoading, isError } = useDonorDetail(donorId)

    return (
        <Modal
            title="Thông tin người hiến máu"
            open={donorId !== null}
            onCancel={onClose}
            footer={null}
            width={860}
            style={{ top: 24, paddingBottom: 24 }}
            destroyOnHidden
        >
            {isLoading ? (
                <Skeleton active paragraph={{ rows: 6 }} />
            ) : isError || !donor ? (
                <Empty description="Không tải được thông tin người hiến" />
            ) : (
                <>
                    {donor.isPermanentlyDeferred && (
                        <Alert
                            type="error"
                            showIcon
                            style={{ marginBottom: 14 }}
                            title="Người hiến thuộc diện CẤM HIẾN MÁU VĨNH VIỄN"
                            description={
                                donor.permanentDeferralReason ||
                                'Hệ thống tự động chặn đặt lịch, tiếp nhận và khám sàng lọc theo TT 26/2013/TT-BYT.'
                            }
                        />
                    )}
                    {!donor.isPermanentlyDeferred &&
                        donor.deferredUntil &&
                        new Date(donor.deferredUntil) > new Date() && (
                            <Alert
                                type="warning"
                                showIcon
                                style={{ marginBottom: 14 }}
                                title={`Đang trong thời gian tạm hoãn hiến máu đến ${fmtDate(donor.deferredUntil)}`}
                                description={donor.permanentDeferralReason || undefined}
                            />
                        )}
                    <Descriptions column={2} size="small" bordered style={{ marginBottom: 16 }}>
                        <Descriptions.Item label="Họ và tên" span={2}>
                            <b>{donor.fullName}</b>
                        </Descriptions.Item>
                        <Descriptions.Item label="Số CCCD">{donor.citizenId}</Descriptions.Item>
                        <Descriptions.Item label="Ngày sinh">{fmtDate(donor.dateOfBirth)}</Descriptions.Item>
                        <Descriptions.Item label="Giới tính">{donor.gender}</Descriptions.Item>
                        <Descriptions.Item label="Số điện thoại">{donor.phoneNumber}</Descriptions.Item>
                        <Descriptions.Item label="Email" span={2}>{donor.email || '—'}</Descriptions.Item>
                        <Descriptions.Item label="Nhóm máu">
                            <BloodGroupTag value={fmtBloodType(donor.bloodType, donor.rhFactor)} />
                        </Descriptions.Item>
                        <Descriptions.Item label="Tổng số lần hiến">{donor.totalDonations}</Descriptions.Item>
                        <Descriptions.Item label="Lần hiến gần nhất" span={2}>
                            {fmtDate(donor.lastDonationDate)}
                        </Descriptions.Item>
                    </Descriptions>

                    <div style={{ fontWeight: 600, marginBottom: 8 }}>Lịch sử hiến máu</div>
                    <Table<DonorHistoryItem>
                        size="small"
                        rowKey="appointmentId"
                        pagination={false}
                        dataSource={donor.donationHistory}
                        locale={{ emptyText: 'Chưa có lịch sử hiến máu' }}
                        scroll={{ x: 720, y: 260 }}
                        columns={[
                            {
                                title: 'Ngày hẹn',
                                render: (_, r) => (
                                    <div>
                                        {fmtDate(r.appointmentDate)}
                                        <div style={{ color: 'var(--c-text-muted)', fontSize: 12 }}>
                                            {r.isWalkIn ? 'Vãng lai' : r.timeSlot}
                                        </div>
                                    </div>
                                ),
                            },
                            { title: 'Đợt hiến', dataIndex: 'campaignName', render: (v) => v || 'Tại viện' },
                            {
                                title: 'Lịch hẹn',
                                render: (_, r) => {
                                    const st = normalizeStatus(r.status)
                                    return <StatusPill tone={STATUS_TONE[st]}>{STATUS_LABEL[st]}</StatusPill>
                                },
                            },
                            {
                                title: 'Sàng lọc',
                                render: (_, r) =>
                                    r.screeningStatus ? (
                                        <div>
                                            {SCREENING_LABEL[r.screeningStatus] ?? r.screeningStatus}
                                            {r.deferralReason && (
                                                <div style={{ color: 'var(--c-danger)', fontSize: 12 }}>{r.deferralReason}</div>
                                            )}
                                        </div>
                                    ) : '—',
                            },
                            {
                                title: 'Lấy máu',
                                render: (_, r) =>
                                    r.sessionStatus ? SESSION_LABEL[r.sessionStatus] ?? r.sessionStatus : '—',
                            },
                            {
                                title: 'Thể tích',
                                dataIndex: 'actualVolumeMl',
                                render: (v) => (v ? `${v} ml` : '—'),
                            },
                        ]}
                    />
                </>
            )}
        </Modal>
    )
}