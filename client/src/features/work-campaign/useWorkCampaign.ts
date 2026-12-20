import { useEffect } from 'react'
import { App } from 'antd'
import type { AxiosError } from 'axios'
import { usePermission } from '@/features/auth/usePermission'
import { PERMISSIONS } from '@/config/permissions'
import { useCampaignDetail } from '@/features/campaigns/hooks'
import { getCampaignBlockReason } from './campaignRules'
import { useWorkCampaignStore } from './workCampaignStore'

/**
 * Đợt hiến máu đang làm việc của nhân sự hiện trường (Tiếp nhận / Sàng lọc / Lấy máu).
 * - Bắt buộc với user có một trong các quyền tác nghiệp: APPOINTMENTS_EDIT, SCREENING_EDIT, SESSION_EDIT.
 * - Tự xác thực lại đợt đã lưu với server (F5, đợt bị hủy / hết hạn / không còn tồn tại).
 */
export function useWorkCampaign() {
    const { message } = App.useApp()
    const { canAny } = usePermission()
    const requireCampaign = canAny([
        PERMISSIONS.APPOINTMENTS_EDIT,
        PERMISSIONS.SCREENING_EDIT,
        PERMISSIONS.SCREENING_APPROVE,
        PERMISSIONS.SESSION_EDIT,
    ])
    const campaign = useWorkCampaignStore((s) => s.campaign)
    const clear = useWorkCampaignStore((s) => s.clear)
    const validCampaignId = typeof campaign?.id === 'string' && campaign.id.length > 0 ? campaign.id : null

    useEffect(() => {
        if (campaign && typeof campaign.id !== 'string') {
            clear()
        }
    }, [campaign, clear])

    const { data, error } = useCampaignDetail(requireCampaign ? validCampaignId : null)

    useEffect(() => {
        if (!data) return
        const reason = getCampaignBlockReason(data)
        if (reason) {
            clear()
            message.warning(reason)
        }
    }, [data, clear, message])

    useEffect(() => {
        const status = (error as AxiosError | null)?.response?.status
        if (status === 400 || status === 403 || status === 404) {
            clear()
            message.warning(
                status === 403
                    ? 'Bạn không còn quyền tác nghiệp với đợt hiến máu đã chọn, vui lòng chọn lại.'
                    : 'Đợt hiến máu đã chọn không hợp lệ hoặc không còn tồn tại, vui lòng chọn lại.',
            )
        }
    }, [error, clear, message])

    return {
        requireCampaign,
        campaign: validCampaignId ? campaign : null,
        campaignId: requireCampaign ? (validCampaignId ?? undefined) : undefined,
        /** true = phải nhập mã đợt trước khi xem dữ liệu */
        blocked: requireCampaign && !validCampaignId,
        clear,
    }
}
