import { useMemo, useState } from 'react'
import { Alert, Button, Select } from 'antd'
import { FieldNumberOutlined } from '@ant-design/icons'
import { campaignsApi } from '@/features/campaigns/campaignsApi'
import { normalizeCampaignStatus } from '@/features/campaigns/format'
import { useCampaigns } from '@/features/campaigns/hooks'
import { parseApiError } from '@/services/apiError'
import { useTodayIso } from '@/shared/utils/date'
import { getCampaignBlockReason } from '../campaignRules'
import { useWorkCampaignStore } from '../workCampaignStore'
import './WorkCampaign.css'

/** Chặn trang hàng chờ cho tới khi chọn một đợt hiến máu đang mở hợp lệ. */
export default function CampaignGate() {
    const setCampaign = useWorkCampaignStore((s) => s.setCampaign)
    const today = useTodayIso()
    const [selectedId, setSelectedId] = useState<string | undefined>(undefined)
    const [loading, setLoading] = useState(false)
    const [error, setError] = useState<string | null>(null)

    const inProgressQuery = useCampaigns({
        status: 'IN_PROGRESS',
        fromDate: today,
        toDate: today,
        pageNumber: 1,
        pageSize: 100,
    })
    const approvedQuery = useCampaigns({
        status: 'APPROVED',
        fromDate: today,
        toDate: today,
        pageNumber: 1,
        pageSize: 100,
    })
    const availableOptions = useMemo(() => {
        const items = [
            ...(inProgressQuery.data?.items ?? []),
            ...(approvedQuery.data?.items ?? []),
        ]
        const seen = new Set<string>()
        return items
            .filter((c) => {
                if (seen.has(c.campaignId)) return false
                seen.add(c.campaignId)
                const st = normalizeCampaignStatus(c.status)
                return (st === 'IN_PROGRESS' || st === 'APPROVED') && getCampaignBlockReason(c) === null
            })
            .map((c) => ({
                value: c.campaignId,
                label: `${c.campaignName} (${c.locationName})`,
            }))
    }, [inProgressQuery.data, approvedQuery.data])

    const submit = async () => {
        if (!selectedId) {
            setError('Vui lòng chọn đợt hiến máu từ danh sách để tiếp tục.')
            return
        }

        setLoading(true)
        setError(null)
        try {
            const campaign = await campaignsApi.get(selectedId)
            const reason = getCampaignBlockReason(campaign)
            if (reason) {
                setError(reason)
                return
            }
            setCampaign({
                id: campaign.campaignId,
                name: campaign.campaignName,
                locationName: campaign.locationName,
            })
        } catch (e) {
            setError(parseApiError(e).message)
        } finally {
            setLoading(false)
        }
    }

    return (
        <div className="wc-gate">
            <div className="wc-gate__icon"><FieldNumberOutlined /></div>
            <h2 className="wc-gate__title">Chọn đợt hiến máu để bắt đầu</h2>
            <p className="wc-gate__desc">
                Hàng chờ, quét mã check-in và đăng ký tại chỗ hoạt động theo từng đợt hiến máu.
                Vui lòng chọn đợt hiến máu đang mở bên dưới để làm việc.
            </p>

            <div style={{ display: 'grid', gap: 12, width: '100%', maxWidth: 460, margin: '0 auto' }}>
                <Select
                    size="large"
                    style={{ width: '100%', textAlign: 'left' }}
                    showSearch
                    optionFilterProp="label"
                    placeholder="Chọn đợt hiến máu đang mở..."
                    notFoundContent="Hiện chưa có đợt hiến máu nào đang mở cho hôm nay."
                    loading={inProgressQuery.isLoading || approvedQuery.isLoading}
                    options={availableOptions}
                    value={selectedId}
                    onChange={(id) => {
                        setSelectedId(id)
                        setError(null)
                    }}
                />
                <Button
                    type="primary"
                    size="large"
                    block
                    loading={loading}
                    disabled={!selectedId}
                    onClick={submit}
                >
                    Vào đợt hiến máu
                </Button>
            </div>

            {error && <Alert className="wc-gate__alert" type="error" showIcon title={error} />}
        </div>
    )
}
