import { useEffect, useMemo, useState } from 'react'
import { App, Avatar, Button, Input, Popconfirm, Space, Table, Tabs } from 'antd'
import { CheckOutlined, QrcodeOutlined, RightOutlined, SearchOutlined } from '@ant-design/icons'
import Can from '@/features/auth/components/Can'
import { PERMISSIONS } from '@/config/permissions'
import DonorDetailModal from '@/features/donors/components/DonorDetailModal'
import WalkInRegistration from '@/features/donors/components/WalkInRegistration'
import { parseApiError } from '@/services/apiError'
import { PageContainer, PageHeader, SectionCard, StatusPill } from '@/shared/components'
import { initials } from '@/shared/utils/string'
import { fmtDate, fmtTime } from '@/shared/formatters/date'
import { useAppointments, useCheckIn } from '../hooks'
import { normalizeStatus, STATUS_LABEL, STATUS_TONE, waitingMinutes } from '../format'
import { useTodayIso } from '@/shared/utils/date'
import { CampaignGate, WorkCampaignBanner, useWorkCampaign } from '@/features/work-campaign'
import ScanCheckInModal from '../components/ScanCheckInModal'
import type { AppointmentListItem, AppointmentStatus } from '../types'
import './ReceptionQueuePage.css'

type Row = Omit<AppointmentListItem, 'status'> & { status: AppointmentStatus }
type TabKey = 'ALL' | 'BOOKED' | 'CHECKED_IN' | 'CLOSED'

const REFRESH_MS = 15_000
const DEFAULT_PAGE_SIZE = 20

export default function ReceptionQueuePage() {
    const { message } = App.useApp()
    const today = useTodayIso()
    const [tab, setTab] = useState<TabKey>('ALL')
    const [page, setPage] = useState(1)
    const [pageSize, setPageSize] = useState(DEFAULT_PAGE_SIZE)
    const [keyword, setKeyword] = useState('')
    const [walkInOpen, setWalkInOpen] = useState(false)
    const [scanOpen, setScanOpen] = useState(false)
    const [detailDonorId, setDetailDonorId] = useState<string | null>(null)
    const [checkingInId, setCheckingInId] = useState<string | null>(null)
    const checkInMutation = useCheckIn()

    // Người có quyền thao tác (APPOINTMENTS_EDIT) bắt buộc làm việc trong 1 đợt hiến máu.
    // Người chỉ có quyền xem (MGT, CLIN) vẫn xem toàn bộ như trước.
    const {
        requireCampaign,
        campaign: workCampaign,
        campaignId,
        blocked,
        clear: clearCampaign,
    } = useWorkCampaign()

    const [prevCampaignId, setPrevCampaignId] = useState(campaignId)
    if (campaignId !== prevCampaignId) {
        setPrevCampaignId(campaignId)
        setPage(1)
    }

    // Tìm kiếm phía server (họ tên / CCCD / SĐT), debounce 400ms
    const [search, setSearch] = useState('')
    useEffect(() => {
        const t = setTimeout(() => {
            setSearch(keyword.trim())
            setPage(1)
        }, 400)
        return () => clearTimeout(t)
    }, [keyword])

    const serverStatus = tab === 'BOOKED' || tab === 'CHECKED_IN' ? tab : undefined
    const { data, isLoading } = useAppointments(
        {
            date: today,
            campaignId,
            status: serverStatus,
            search: search || undefined,
            page: tab === 'CLOSED' ? 1 : page,
            pageSize: tab === 'CLOSED' ? 100 : pageSize,
        },
        { enabled: !blocked, refetchInterval: REFRESH_MS },
    )

    const rows: Row[] = useMemo(
        () => (data?.items ?? []).map((i) => ({ ...i, status: normalizeStatus(i.status) })),
        [data],
    )

    const visible = useMemo(() => {
        if (tab === 'CLOSED') {
            return rows.filter((r) => r.status === 'CANCELLED' || r.status === 'NO_SHOW')
        }
        return rows
    }, [rows, tab])

    const serverTotal = data?.totalCount ?? rows.length
    const allLoadedOnPage = tab === 'ALL' && serverTotal <= rows.length
    const count = (keys: AppointmentStatus[]) => rows.filter((r) => keys.includes(r.status)).length
    const tabItems: { key: TabKey; label: string; n?: number }[] = [
        { key: 'ALL', label: 'Tất cả', n: tab === 'ALL' ? serverTotal : undefined },
        {
            key: 'BOOKED',
            label: 'Đã đặt lịch',
            n: tab === 'BOOKED' ? serverTotal : allLoadedOnPage ? count(['BOOKED']) : undefined,
        },
        {
            key: 'CHECKED_IN',
            label: 'Đã check-in',
            n: tab === 'CHECKED_IN' ? serverTotal : allLoadedOnPage ? count(['CHECKED_IN']) : undefined,
        },
        {
            key: 'CLOSED',
            label: 'Hủy / Vắng',
            n: tab === 'CLOSED' ? visible.length : allLoadedOnPage ? count(['CANCELLED', 'NO_SHOW']) : undefined,
        },
    ]

    const waits = rows
        .filter((r) => r.status === 'CHECKED_IN')
        .map((r) => waitingMinutes(r.checkedInAt))
        .filter((m): m is number => m !== null)
    const avgWait = waits.length ? Math.round(waits.reduce((a, b) => a + b, 0) / waits.length) : null

    const handleManualCheckIn = async (row: Row) => {
        setCheckingInId(row.appointmentId)
        try {
            const res = await checkInMutation.mutateAsync({
                qrCodeToken: row.qrCodeToken,
                campaignId,
            })
            message.success(`${res.donorName}: check-in thủ công thành công`)
        } catch (e) {
            message.error(parseApiError(e).message)
        } finally {
            setCheckingInId(null)
        }
    }

    const header = (
        <PageHeader
            breadcrumb={[{ title: 'Tiếp nhận & Sàng lọc' }, { title: 'Hàng chờ tiếp nhận' }]}
            title="Hàng chờ tiếp nhận"
            subtitle="Theo dõi và tiếp nhận người hiến máu theo lịch hẹn hôm nay."
            extra={
                <div className="date-chip">
                    <small>Hôm nay</small>
                    <b>{fmtDate(today)}</b>
                </div>
            }
        />
    )

    // Chưa nhập mã đợt: giao diện rỗng, chỉ có ô nhập mã
    if (blocked) {
        return (
            <PageContainer>
                {header}
                <CampaignGate />
            </PageContainer>
        )
    }

    return (
        <PageContainer>
            {header}

            {requireCampaign && workCampaign && (
                <WorkCampaignBanner campaign={workCampaign} onChange={clearCampaign} />
            )}

            <div className="rq-quick">
                <div className="rq-quick-icon"><QrcodeOutlined /></div>
                <div className="rq-quick-body">
                    <div className="rq-quick-eyebrow">CHECK-IN NHANH</div>
                    <div className="rq-quick-title">Quét mã QR check-in</div>
                    <div className="rq-quick-desc">
                        Quét mã trên phiếu hẹn hoặc ứng dụng của người hiến để tự động thêm vào hàng chờ.
                    </div>
                </div>
                <div className="rq-quick-actions">
                    <Can do={PERMISSIONS.APPOINTMENTS_EDIT}>
                        <Button
                            type="primary"
                            size="large"
                            icon={<QrcodeOutlined />}
                            onClick={() => setScanOpen(true)}
                        >
                            Mở máy quét
                        </Button>
                    </Can>
                    {/* Tạo lịch walk-in cần cả hai quyền: tạo hồ sơ người hiến + tạo lịch hẹn */}
                    <Can do={[PERMISSIONS.DONORS_EDIT, PERMISSIONS.APPOINTMENTS_EDIT]} all>
                        <Button size="large" onClick={() => setWalkInOpen(true)}>
                            Đăng ký tại chỗ
                        </Button>
                    </Can>
                </div>
            </div>

            {walkInOpen && (
                <Can do={[PERMISSIONS.DONORS_EDIT, PERMISSIONS.APPOINTMENTS_EDIT]} all>
                    <WalkInRegistration onClose={() => setWalkInOpen(false)} />
                </Can>
            )}

            <SectionCard noPadding>
                <div className="rq-toolbar">
                    <Tabs
                        className="rq-tabs"
                        activeKey={tab}
                        onChange={(k) => {
                            setTab(k as TabKey)
                            setPage(1)
                        }}
                        items={tabItems.map((t) => ({
                            key: t.key,
                            label: (
                                <span className="rq-tab-label">
                                    {t.label}
                                    {t.n !== undefined && <span className="rq-tab-count">{t.n}</span>}
                                </span>
                            ),
                        }))}
                    />
                    <Input
                        className="rq-search"
                        allowClear
                        prefix={<SearchOutlined />}
                        placeholder="Tìm tên, CCCD hoặc SĐT người hiến..."
                        value={keyword}
                        onChange={(e) => setKeyword(e.target.value)}
                    />
                </div>

                <Table<Row>
                    rowKey="appointmentId"
                    loading={isLoading}
                    dataSource={visible}
                    pagination={{
                        current: page,
                        pageSize,
                        total: tab === 'CLOSED' ? visible.length : serverTotal,
                        showSizeChanger: true,
                        pageSizeOptions: ['10', '20', '50', '100'],
                        showTotal: (total) => `Tổng ${total} lịch hẹn`,
                        onChange: (p, ps) => {
                            setPage(p)
                            setPageSize(ps)
                        },
                    }}
                    scroll={{ x: 960 }}
                    locale={{ emptyText: 'Chưa có người hiến nào trong hàng chờ' }}
                    columns={[
                        {
                            title: 'STT',
                            width: 70,
                            render: (_, __, i) => (
                                <span className="tabular-nums">{String((page - 1) * pageSize + i + 1).padStart(2, '0')}</span>
                            ),
                        },
                        {
                            title: 'Họ và tên',
                            render: (_, r) => (
                                <div className="rq-name">
                                    <Avatar className="rq-avatar">{initials(r.donorName)}</Avatar>
                                    <div>
                                        <b>{r.donorName}</b>
                                        <small>{r.donorCitizenId}</small>
                                    </div>
                                </div>
                            ),
                        },
                        { title: 'Giờ hẹn', render: (_, r) => <b>{r.isWalkIn ? 'Vãng lai' : r.timeSlot || '—'}</b> },
                        {
                            title: 'Khai báo y tế',
                            render: (_, r) => (
                                <StatusPill tone={r.hasPreScreeningSurvey ? 'success' : 'warning'} dot={false}>
                                    {r.hasPreScreeningSurvey ? 'Đã khai báo' : 'Chưa khai báo'}
                                </StatusPill>
                            ),
                        },
                        { title: 'Giờ check-in', render: (_, r) => <span className="tabular-nums">{fmtTime(r.checkedInAt)}</span> },
                        {
                            title: 'Thời gian chờ',
                            render: (_, r) => {
                                const m = r.status === 'CHECKED_IN' ? waitingMinutes(r.checkedInAt) : null
                                return m === null ? '—' : <span className="rq-wait">{m} phút</span>
                            },
                        },
                        {
                            title: 'Trạng thái',
                            render: (_, r) => <StatusPill tone={STATUS_TONE[r.status]}>{STATUS_LABEL[r.status]}</StatusPill>,
                        },
                        {
                            title: 'Thao tác',
                            width: 150,
                            render: (_, r) => (
                                <Space size="small">
                                    {r.status === 'BOOKED' && (
                                        <Can do={PERMISSIONS.APPOINTMENTS_EDIT}>
                                            <Popconfirm
                                                title={`Xác nhận check-in thủ công cho ${r.donorName}?`}
                                                okText="Check-in"
                                                cancelText="Hủy"
                                                onConfirm={() => handleManualCheckIn(r)}
                                            >
                                                <Button
                                                    type="primary"
                                                    size="small"
                                                    icon={<CheckOutlined />}
                                                    loading={checkingInId === r.appointmentId}
                                                >
                                                    Check-in
                                                </Button>
                                            </Popconfirm>
                                        </Can>
                                    )}
                                    <Can do={PERMISSIONS.DONORS_VIEW}>
                                        <Button
                                            type="text"
                                            icon={<RightOutlined />}
                                            aria-label={`Xem chi tiết ${r.donorName}`}
                                            onClick={() => setDetailDonorId(r.donorId)}
                                        />
                                    </Can>
                                </Space>
                            ),
                        },
                    ]}
                />

                <div className="rq-foot">
                    <span>Hiển thị {visible.length} người hiến trong hàng chờ</span>
                    <span>Thời gian chờ trung bình: <b className="tabular-nums">{avgWait === null ? '—' : `${avgWait} phút`}</b></span>
                </div>
            </SectionCard>

            {requireCampaign && workCampaign && (
                <ScanCheckInModal
                    open={scanOpen}
                    campaignId={workCampaign.id}
                    onClose={() => setScanOpen(false)}
                />
            )}

            <DonorDetailModal donorId={detailDonorId} onClose={() => setDetailDonorId(null)} />
        </PageContainer>
    )
}
