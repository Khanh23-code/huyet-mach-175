import { useMemo } from 'react'
import { useAuthStore } from '@/features/auth/authStore'
import { getInitials } from '@/shared/utils/string'

export { getInitials } from '@/shared/utils/string'

const ROLE_DISPLAY_NAME: Record<string, string> = {
    SYS: 'Quản trị hệ thống',
    MGT: 'Ban Giám đốc / Quản lý',
    CLIN_DOCTOR: 'Bác sĩ Lâm sàng',
    CLIN_NURSE: 'Điều dưỡng Lâm sàng',
    SCREENING_DOCTOR: 'Bác sĩ Khám sàng lọc',
    PHLEBOTOMIST: 'KTV Tiếp nhận & Lấy máu',
    INVENTORY_TECH: 'KTV Kho & Điều phối máu',
    LAB_TECH: 'KTV Xét nghiệm',
    PROCESSING_TECH: 'KTV Điều chế chế phẩm',
    BB_HEAD: 'Trưởng khoa / KTV trưởng NHM',
}

function formatRoleName(code: string): string {
    return ROLE_DISPLAY_NAME[code.toUpperCase()] ?? code
}

/**
 * Đọc thông tin user hiện tại từ authStore.
 * Việc gọi GET /api/Auth/me đã chuyển sang <AuthGate /> (chạy 1 lần khi mở app).
 */
export function useCurrentUser() {
    const user = useAuthStore((s) => s.user)
    const accessToken = useAuthStore((s) => s.accessToken)

    return useMemo(() => {
        const fullName = user?.fullName?.trim() || user?.username || ''

        return {
            user,
            fullName,
            displayName: fullName,
            // Hiển thị tên vai trò tiếng Việt, không dùng để quyết định quyền
            roleLabel: user?.roles?.map(formatRoleName).join(' - ') ?? '',
            initials: fullName ? getInitials(fullName) : '',
            loading: Boolean(accessToken) && !fullName,
        }
    }, [user, accessToken])
}