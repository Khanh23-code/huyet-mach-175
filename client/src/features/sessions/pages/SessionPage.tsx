import { useEffect, useMemo, useState } from 'react'
import { Empty, Skeleton } from 'antd'
import { usePermission } from '@/features/auth/usePermission'
import { PERMISSIONS } from '@/config/permissions'
import { CampaignGate, WorkCampaignBanner, useWorkCampaign } from '@/features/work-campaign'
import { PageContainer, PageHeader, SectionCard } from '@/shared/components'
import { fmtDate } from '@/shared/formatters/date'
import { todayIso } from '@/shared/utils/date'
import { useSessionDetail, useSessionQueue } from '../hooks'
import SessionQueue from '../components/SessionQueue'
import SessionWorkspace from '../components/SessionWorkspace'
import type { SessionStatus } from '../types'
import './SessionPage.css'

const REFRESH_MS = 15_000

export default function SessionPage() {
    const { can } = usePermission()
    const wc = useWorkCampaign()
    const today = useMemo(todayIso, [])

    const [filter, setFilter] = useState<SessionStatus>('WAITING_COLLECTION')
    const [keyword, setKeyword] = useState('')
    const [search, setSearch] = useState('')
    const [selectedId, setSelectedId] = useState<string | null>(null)

    useEffect(() => {
        const t = setTimeout(() => setSearch(keyword.trim()), 400)
        return () => clearTimeout(t)
    }, [keyword])

    useEffect(() => {
        setSelectedId(null)
    }, [wc.campaignId])

    const { data, isLoading } = useSessionQueue(
        { date: today, campaignId: wc.campaignId, status: filter, search: search || undefined, pageNumber: 1, pageSize: 100 },
        { enabled: !wc.blocked, refetchInterval: REFRESH_MS },
    )
    const items = useMemo(() => data?.items ?? [], [data])

    useEffect(() => {
        if (selectedId !== null) return
        if (items[0]) setSelectedId(items[0].sessionId)
    }, [items, selectedId])

    const { data: detail, isLoading: detailLoading, isError: detailError } = useSessionDetail(selectedId)

    const handleFilterChange = (f: SessionStatus) => {
        setFilter(f)
        setSelectedId(null)
    }

    const handleClosed = () => {
        const next = items.find((i) => i.status === 'WAITING_COLLECTION' && i.sessionId !== selectedId)
        setSelectedId(next ? next.sessionId : null)
    }

    const header = (
        <PageHeader
            breadcrumb={[{ title: 'Tiếp nhận & Sàng lọc' }, { title: 'Phiên lấy máu' }]}
            title="Phiên lấy máu"
            subtitle="Quản lý người hiến đạt tiêu chuẩn, ghi nhận thông tin thu thập và sự cố phát sinh."
            extra={
                <div className="date-chip">
                    <small>Hôm nay</small>
                    <b>{fmtDate(today)}</b>
                </div>
            }
        />
    )

    if (wc.blocked) {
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

            {wc.requireCampaign && wc.campaign && (
                <WorkCampaignBanner campaign={wc.campaign} onChange={wc.clear} />
            )}

            <div className="ss-layout">
                <SessionQueue
                    items={items}
                    loading={isLoading}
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
                            onClosed={handleClosed}
                        />
                    )}
                </div>
            </div>
        </PageContainer>
    )
}