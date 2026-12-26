import { useEffect, useMemo, useState } from 'react'
import { Button, Empty, Skeleton, Space, Tabs } from 'antd'
import { InboxOutlined } from '@ant-design/icons'
import { usePermission } from '@/features/auth/usePermission'
import { PERMISSIONS } from '@/config/permissions'
import { CampaignGate, WorkCampaignBanner, useWorkCampaign } from '@/features/work-campaign'
import { PageContainer, PageHeader, SectionCard } from '@/shared/components'
import { fmtDate } from '@/shared/formatters/date'
import { useTodayIso } from '@/shared/utils/date'
import { useSessionDetail, useSessionQueue } from '../hooks'
import BagLotsModal from '../components/BagLotsModal'
import SessionQueue from '../components/SessionQueue'
import SessionWorkspace from '../components/SessionWorkspace'
import TransportHandoverTab from '../components/TransportHandoverTab'
import type { SessionStatus } from '../types'
import './SessionPage.css'

const REFRESH_MS = 15_000
const PAGE_SIZE = 20

export default function SessionPage() {
    const { can, canAny } = usePermission()
    const wc = useWorkCampaign()
    const today = useTodayIso()

    const [activeTab, setActiveTab] = useState<'sessions' | 'transport'>('sessions')
    const [bagLotsOpen, setBagLotsOpen] = useState(false)
    const [filter, setFilter] = useState<SessionStatus>('WAITING_COLLECTION')
    const [pageNumber, setPageNumber] = useState(1)
    const [keyword, setKeyword] = useState('')
    const [search, setSearch] = useState('')
    const [selectedId, setSelectedId] = useState<string | null>(null)

    const [prevCampaignId, setPrevCampaignId] = useState(wc.campaignId)
    if (wc.campaignId !== prevCampaignId) {
        setPrevCampaignId(wc.campaignId)
        setSelectedId(null)
        setPageNumber(1)
    }

    useEffect(() => {
        const t = setTimeout(() => {
            setSearch(keyword.trim())
            setPageNumber(1)
        }, 400)
        return () => clearTimeout(t)
    }, [keyword])

    const { data, isLoading } = useSessionQueue(
        { date: today, campaignId: wc.campaignId, status: filter, search: search || undefined, pageNumber, pageSize: PAGE_SIZE },
        { enabled: !wc.blocked && activeTab === 'sessions', refetchInterval: REFRESH_MS },
    )
    const items = useMemo(() => data?.items ?? [], [data])

    useEffect(() => {
        if (selectedId !== null) return
        if (items[0]) setSelectedId(items[0].sessionId)
    }, [items, selectedId])

    const { data: detail, isLoading: detailLoading, isError: detailError } = useSessionDetail(selectedId)

    const handleFilterChange = (f: SessionStatus) => {
        setFilter(f)
        setPageNumber(1)
        setSelectedId(null)
    }

    const handleClosed = () => {
        const next = items.find((i) => i.status === 'WAITING_COLLECTION' && i.sessionId !== selectedId)
        setSelectedId(next ? next.sessionId : null)
    }

    const canEditBagLots = canAny([PERMISSIONS.SESSION_EDIT, PERMISSIONS.INVENTORY_EDIT])

    const header = (
        <PageHeader
            breadcrumb={[{ title: 'Tiếp nhận & Sàng lọc' }, { title: 'Phiên lấy máu' }]}
            title="Phiên lấy máu & Bàn giao vận chuyển"
            subtitle="Chọn lô túi, theo dõi thời gian thu gom, đối chiếu ống mẫu, hậu hiến và đóng thùng vận chuyển về Ngân hàng máu."
            extra={
                <Space size={12}>
                    <Button icon={<InboxOutlined />} onClick={() => setBagLotsOpen(true)}>
                        Quản lý Lô túi
                    </Button>
                    <div className="date-chip">
                        <small>Hôm nay</small>
                        <b>{fmtDate(today)}</b>
                    </div>
                </Space>
            }
        />
    )

    if (wc.blocked) {
        return (
            <PageContainer>
                {header}
                <CampaignGate />
                <BagLotsModal open={bagLotsOpen} canEdit={canEditBagLots} onClose={() => setBagLotsOpen(false)} />
            </PageContainer>
        )
    }

    return (
        <PageContainer>
            {header}

            {wc.requireCampaign && wc.campaign && (
                <WorkCampaignBanner campaign={wc.campaign} onChange={wc.clear} />
            )}

            <Tabs
                activeKey={activeTab}
                onChange={(k) => setActiveTab(k as 'sessions' | 'transport')}
                items={[
                    {
                        key: 'sessions',
                        label: 'Phòng lấy máu & Theo dõi hậu hiến',
                        children: (
                            <div className="ss-layout">
                                <SessionQueue
                                    items={items}
                                    loading={isLoading}
                                    totalCount={data?.totalCount ?? items.length}
                                    page={pageNumber}
                                    pageSize={PAGE_SIZE}
                                    onPageChange={setPageNumber}
                                    selectedId={selectedId}
                                    onSelect={setSelectedId}
                                    filter={filter}
                                    onFilterChange={handleFilterChange}
                                    keyword={keyword}
                                    onKeywordChange={setKeyword}
                                />

                                <div className="ss-detail">
                                    {selectedId === null ? (
                                        <SectionCard>
                                            <Empty description="Chọn một người hiến trong hàng chờ để bắt đầu lấy máu" />
                                        </SectionCard>
                                    ) : detailLoading ? (
                                        <SectionCard>
                                            <Skeleton active paragraph={{ rows: 10 }} />
                                        </SectionCard>
                                    ) : detailError || !detail ? (
                                        <SectionCard>
                                            <Empty description="Không tải được thông tin phiên lấy máu" />
                                        </SectionCard>
                                    ) : (
                                        <SessionWorkspace
                                            key={detail.sessionId}
                                            detail={detail}
                                            canEdit={can(PERMISSIONS.SESSION_EDIT)}
                                            onOpenBagLots={() => setBagLotsOpen(true)}
                                            onClosed={handleClosed}
                                        />
                                    )}
                                </div>
                            </div>
                        ),
                    },
                    {
                        key: 'transport',
                        label: 'Đóng thùng & Bàn giao vận chuyển',
                        children: (
                            <TransportHandoverTab
                                campaignId={wc.campaignId}
                                date={today}
                                canDispatch={can(PERMISSIONS.SESSION_EDIT)}
                                canReceiveAtBbnk={can(PERMISSIONS.INVENTORY_EDIT)}
                            />
                        ),
                    },
                ]}
            />

            <BagLotsModal open={bagLotsOpen} canEdit={canEditBagLots} onClose={() => setBagLotsOpen(false)} />
        </PageContainer>
    )
}
