import {
    fmtOperatingDays,
    normalizeCampaignStatus,
    normalizeCampaignType,
    normalizeOperatingDaysList,
} from '@/features/campaigns/format'
import type { CampaignDetail } from '@/features/campaigns/types'
import { formatDateOnly } from '@/shared/formatters/date'
import { getTodayIso } from '@/shared/utils/date'

const OPEN_STATUSES = ['APPROVED', 'IN_PROGRESS']
const DAY_CODES = ['SUN', 'MON', 'TUE', 'WED', 'THU', 'FRI', 'SAT'] as const

const STATUS_TEXT: Record<string, string> = {
    DRAFT: 'Bản nháp',
    PENDING_APPROVAL: 'Chờ duyệt',
    REJECTED: 'Bị từ chối',
    COMPLETED: 'Đã hoàn thành',
    CANCELLED: 'Đã hủy',
}

/** Trả về lý do không được làm việc với đợt này, hoặc null nếu hợp lệ. */
export function getCampaignBlockReason(
    c: Pick<CampaignDetail, 'status' | 'startDate' | 'endDate'> & {
        campaignType?: CampaignDetail['campaignType']
        operatingDays?: CampaignDetail['operatingDays']
    },
): string | null {
    const status = normalizeCampaignStatus(c.status)
    if (!OPEN_STATUSES.includes(status)) {
        return `Đợt hiến máu đang ở trạng thái "${STATUS_TEXT[status] ?? status}", chỉ đợt đã duyệt hoặc đang diễn ra mới được tiếp nhận.`
    }

    const today = getTodayIso()
    const start = c.startDate.slice(0, 10)
    const end = c.endDate.slice(0, 10)
    if (today < start) return `Đợt hiến máu chưa bắt đầu (bắt đầu ngày ${formatDateOnly(start)}).`
    if (today > end) return `Đợt hiến máu đã kết thúc (ngày ${formatDateOnly(end)}).`

    if (c.campaignType !== undefined && normalizeCampaignType(c.campaignType) === 'RECURRING') {
        const [y, m, d] = today.split('-').map(Number)
        const todayCode = DAY_CODES[new Date(y, m - 1, d).getDay()]
        const allowedDays = normalizeOperatingDaysList(c.operatingDays)
        if (allowedDays.length === 0 || !allowedDays.includes(todayCode)) {
            const configured = fmtOperatingDays(c.operatingDays)
            return `Hôm nay (${fmtOperatingDays(todayCode)}) không thuộc lịch hoạt động định kỳ của đợt (${configured || 'chưa cấu hình'}).`
        }
    }

    return null
}
