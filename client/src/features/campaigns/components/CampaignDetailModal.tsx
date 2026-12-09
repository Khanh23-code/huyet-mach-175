import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import {
    App,
    Button,
    Col,
    Descriptions,
    Divider,
    Modal,
    Popconfirm,
    Progress,
    Row,
    Skeleton,
    Space,
    Statistic,
} from 'antd'
import {
    BarChartOutlined,
    CheckCircleOutlined,
    CloseCircleOutlined,
    FileExcelOutlined,
    PlayCircleOutlined,
} from '@ant-design/icons'
import { StatusPill } from '@/shared/components'
import ConfigCard from './ConfigCard'
import CancelCampaignModal from './CancelCampaignModal'
import ImportDonorsModal from './ImportDonorsModal'
import { usePermission } from '@/features/auth/usePermission'
import { PERMISSIONS } from '@/config/permissions'
import { useCampaignDetail, useUpdateCampaignStatus } from '../hooks'
import {
    CAMPAIGN_STATUS_LABEL,
    CAMPAIGN_STATUS_TONE,
    CAMPAIGN_TYPE_LABEL,
    CAMPAIGN_TYPE_TONE,
    fmtDate,
    fmtDateTime,
    fmtOperatingDays,
    normalizeCampaignStatus,
    normalizeCampaignType,
} from '../format'
import { parseApiError } from '@/services/apiError'
import type { CampaignListItem, CampaignStatus } from '../types'

interface Props {
    campaignId?: string | null
    campaign?: CampaignListItem | null
    site?: any
    onClose: () => void
}

export default function CampaignDetailModal({ campaignId, campaign, site, onClose }: Props) {
    const id = campaignId ?? campaign?.campaignId ?? site?.siteId ?? null
    const navigate = useNavigate()
    const { message } = App.useApp()
    const [isCancelOpen, setIsCancelOpen] = useState(false)
    const [isImportOpen, setIsImportOpen] = useState(false)
    const { data: detail, isLoading } = useCampaignDetail(id)
    const updateStatusMutation = useUpdateCampaignStatus()

    const status = detail ? normalizeCampaignStatus(detail.status) : 'DRAFT'
    const campaignType = detail ? normalizeCampaignType(detail.campaignType) : 'EVENT'
    const isClosed = status === 'REJECTED' || status === 'CANCELLED'

    const { canAccess } = usePermission()
    const canViewSummary = canAccess(PERMISSIONS.CAMPAIGN_VIEW) && (status === 'IN_PROGRESS' || status === 'COMPLETED' || status === 'CANCELLED')
    const canImportExcel = canAccess(PERMISSIONS.CAMPAIGN_EDIT) && (status === 'APPROVED' || status === 'IN_PROGRESS')
    const hasTopActions = canViewSummary || canImportExcel

    const canStart = canAccess(PERMISSIONS.CAMPAIGN_EDIT) && status === 'APPROVED'
    const canComplete = canAccess(PERMISSIONS.CAMPAIGN_EDIT) && status === 'IN_PROGRESS'
    const canCancel = canAccess(PERMISSIONS.CAMPAIGN_CANCEL) && (status === 'APPROVED' || status === 'IN_PROGRESS')

    const handleUpdateStatus = async (newStatus: CampaignStatus, label: string) => {
        if (!id) return
        try {
            await updateStatusMutation.mutateAsync({ id, status: newStatus })
            message.success(`Đã cập nhật trạng thái chiến dịch: ${label}`)
        } catch (e) {
            message.error(parseApiError(e).message)
        }
    }

    return (
        <Modal
            title={
                <>
                    Chi tiết đợt hiến máu
                    {id !== null && <span className="ds-code ds-code--title">ID: {id}</span>}
                </>
            }
            open={id !== null}
            onCancel={onClose}
            style={{ top: 24, paddingBottom: 24 }}
            styles={{
                body: {
                    maxHeight: 'calc(85vh - 110px)',
                    overflowY: 'auto',
                    paddingRight: 8,
                },
            }}
            footer={
                detail ? (
                    <div style={{ display: 'flex', flexDirection: 'column', gap: 10, width: '100%' }}>
                        {hasTopActions && (
                            <div style={{ display: 'flex', justifyContent: 'flex-start', gap: 8, flexWrap: 'wrap' }}>
                                {canViewSummary && (
                                    <Button
                                        icon={<BarChartOutlined />}
                                        onClick={() => {
                                            onClose()
                                            navigate(`/campaigns/${id}/summary`)
                                        }}
                                    >
                                        Báo cáo tổng kết
                                    </Button>
                                )}
                                {canImportExcel && (
                                    <Button
                                        icon={<FileExcelOutlined />}
                                        onClick={() => setIsImportOpen(true)}
                                    >
                                        Nhập Excel
                                    </Button>
                                )}
                            </div>
                        )}
                        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', width: '100%' }}>
                            <Space>
                                {canStart && (
                                    <Popconfirm
                                        title="Bắt đầu đợt hiến máu này?"
                                        description="Đợt hiến sẽ chuyển sang Đang diễn ra và mở tiếp nhận check-in."
                                        okText="Bắt đầu"
                                        cancelText="Hủy"
                                        onConfirm={() => handleUpdateStatus('IN_PROGRESS', 'Đang diễn ra')}
                                    >
                                        <Button
                                            type="primary"
                                            icon={<PlayCircleOutlined />}
                                            loading={updateStatusMutation.isPending}
                                        >
                                            Bắt đầu diễn ra
                                        </Button>
                                    </Popconfirm>
                                )}
                                {canComplete && (
                                    <Popconfirm
                                        title="Hoàn thành chiến dịch này?"
                                        description="Sau khi hoàn thành, đợt hiến sẽ đóng tiếp nhận và tạo báo cáo tổng kết."
                                        okText="Hoàn thành"
                                        cancelText="Hủy"
                                        onConfirm={() => handleUpdateStatus('COMPLETED', 'Đã hoàn thành')}
                                    >
                                        <Button
                                            type="primary"
                                            icon={<CheckCircleOutlined />}
                                            style={{ background: 'var(--c-purple)', borderColor: 'var(--c-purple)' }}
                                            loading={updateStatusMutation.isPending}
                                        >
                                            Hoàn thành chiến dịch
                                        </Button>
                                    </Popconfirm>
                                )}
                                {canCancel && (
                                    <Button
                                        danger
                                        icon={<CloseCircleOutlined />}
                                        onClick={() => setIsCancelOpen(true)}
                                    >
                                        Hủy đợt hiến
                                    </Button>
                                )}
                            </Space>
                            <Button onClick={onClose}>Đóng</Button>
                        </div>
                    </div>
                ) : null
            }
            width={780}
            destroyOnHidden
        >
            {isLoading || !detail ? (
                <Skeleton active paragraph={{ rows: 8 }} />
            ) : (
                <>
                    <div className="ds-stat-box">
                        <Row gutter={[16, 16]}>
                            <Col span={6}>
                                <Statistic
                                    title="Đã đăng ký"
                                    value={detail.totalRegistered}
                                    suffix={`/ ${detail.targetDonations}`}
                                />
                            </Col>
                            <Col span={6}>
                                <Statistic
                                    title="Đã điểm danh"
                                    value={detail.totalCheckedIn}
                                    valueStyle={{ color: 'var(--c-info)' }}
                                />
                            </Col>
                            <Col span={6}>
                                <Statistic
                                    title="Đã thu gom (túi)"
                                    value={detail.totalCollected}
                                    valueStyle={{ color: 'var(--c-primary)' }}
                                />
                            </Col>
                            <Col span={6}>
                                <Statistic
                                    title="Còn lại"
                                    value={Math.max(0, detail.remainingDays)}
                                    suffix="ngày"
                                />
                            </Col>
                        </Row>

                        {!isClosed ? (
                            <div style={{ marginTop: 12 }}>
                                <div className="ds-progress-labels">
                                    <span>Tiến độ hoàn thành chỉ tiêu</span>
                                    <b>{detail.completionRate}%</b>
                                </div>
                                <Progress
                                    percent={Math.min(100, Math.round(detail.completionRate))}
                                    strokeColor={status === 'COMPLETED' ? 'var(--c-purple)' : 'var(--c-primary)'}
                                />
                            </div>
                        ) : (
                            <div className="ds-closed-alert" style={{ marginTop: 12 }}>
                                <CloseCircleOutlined />
                                <span>
                                    {status === 'REJECTED'
                                        ? 'Đề xuất chiến dịch này đã bị từ chối - Không mở tiếp nhận đăng ký'
                                        : `Đợt hiến máu đã bị hủy${detail.cancellationReason ? ` - Lý do: ${detail.cancellationReason}` : ' - Đã dừng tiếp nhận người hiến máu'}`}
                                </span>
                            </div>
                        )}
                    </div>

                    <Descriptions column={2} size="small" bordered style={{ marginBottom: 16 }}>
                        <Descriptions.Item label="Campaign ID" span={2}>
                            <b className="tabular-nums">{detail.campaignId}</b>
                        </Descriptions.Item>
                        <Descriptions.Item label="Tên chiến dịch" span={2}>
                            <b>{detail.campaignName}</b>
                        </Descriptions.Item>
                        <Descriptions.Item label="Hình thức">
                            <StatusPill tone={CAMPAIGN_TYPE_TONE[campaignType]} dot={false}>
                                {CAMPAIGN_TYPE_LABEL[campaignType]}
                            </StatusPill>
                        </Descriptions.Item>
                        <Descriptions.Item label="Trạng thái">
                            <StatusPill
                                tone={CAMPAIGN_STATUS_TONE[status]}
                                pulse={status === 'IN_PROGRESS'}
                            >
                                {CAMPAIGN_STATUS_LABEL[status]}
                            </StatusPill>
                        </Descriptions.Item>
                        <Descriptions.Item label="Địa điểm" span={2}>
                            {detail.locationName}
                        </Descriptions.Item>
                        <Descriptions.Item label="Thời gian diễn ra">
                            {fmtDate(detail.startDate)} – {fmtDate(detail.endDate)}
                        </Descriptions.Item>
                        <Descriptions.Item label="Chỉ tiêu thu gom">
                            <b>{detail.targetDonations}</b> túi máu
                            {detail.maxCapacity ? ` (Sức chứa tối đa: ${detail.maxCapacity})` : ''}
                        </Descriptions.Item>
                        {campaignType === 'RECURRING' && detail.operatingDays && (
                            <Descriptions.Item label="Ngày định kỳ" span={2}>
                                {fmtOperatingDays(detail.operatingDays)}
                            </Descriptions.Item>
                        )}
                        <Descriptions.Item label="Người tạo">
                            {detail.createdByName}
                        </Descriptions.Item>
                        <Descriptions.Item label="Thời gian tạo">
                            {fmtDateTime(detail.createdAt)}
                        </Descriptions.Item>
                        {detail.approvedByName && (
                            <>
                                <Descriptions.Item label="Người duyệt">
                                    {detail.approvedByName}
                                </Descriptions.Item>
                                <Descriptions.Item label="Thời gian duyệt">
                                    {fmtDateTime(detail.approvedAt)}
                                </Descriptions.Item>
                            </>
                        )}
                        {detail.cancelledByName && (
                            <>
                                <Descriptions.Item label="Người hủy">
                                    {detail.cancelledByName}
                                </Descriptions.Item>
                                <Descriptions.Item label="Thời gian hủy">
                                    {fmtDateTime(detail.cancelledAt)}
                                </Descriptions.Item>
                            </>
                        )}
                        {detail.rejectionReason && (
                            <Descriptions.Item label="Lý do từ chối" span={2}>
                                <span style={{ color: 'var(--c-danger)', fontWeight: 500 }}>{detail.rejectionReason}</span>
                            </Descriptions.Item>
                        )}
                        {detail.cancellationReason && (
                            <Descriptions.Item label="Lý do hủy đợt hiến" span={2}>
                                <span style={{ color: 'var(--c-danger)', fontWeight: 500 }}>{detail.cancellationReason}</span>
                            </Descriptions.Item>
                        )}
                        {detail.description && (
                            <Descriptions.Item label="Mô tả / Ghi chú" span={2}>
                                {detail.description}
                            </Descriptions.Item>
                        )}
                    </Descriptions>

                    <Divider style={{ margin: '16px 0' }} />

                    <ConfigCard
                        label="Khung giờ & Sức chứa ca hiến"
                        title="Các slot tiếp nhận người hiến"
                        subtitle={`Campaign ID: ${detail.campaignId} - Tổng ${detail.slots?.length ?? 0} khung giờ`}
                        slots={detail.slots}
                        highlight
                    />
                </>
            )}

            <CancelCampaignModal
                campaign={detail ?? null}
                open={isCancelOpen}
                onClose={() => setIsCancelOpen(false)}
            />

            <ImportDonorsModal
                campaignId={id}
                campaignName={detail?.campaignName}
                open={isImportOpen}
                onClose={() => setIsImportOpen(false)}
            />
        </Modal>
    )
}
