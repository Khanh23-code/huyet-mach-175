export const ROLE_PRESETS: Record<string, string[]> = {
    SYS: ['USERS_VIEW', 'USERS_EDIT', 'ROLES_VIEW', 'ROLES_EDIT', 'SYSTEM_CONFIG_EDIT', 'AUDIT_VIEW'],
    MGT: ['*_VIEW', 'CAMPAIGN_APPROVE', 'CAMPAIGN_CANCEL', 'DISPOSAL_APPROVE', '!USERS_*', '!ROLES_*'],
    CLIN_DOCTOR: [
        'BLOOD_REQUEST_VIEW',
        'BLOOD_REQUEST_EDIT',
        'BLOOD_REQUEST_CANCEL',
        'BLOOD_RETURN_VIEW',
    ],
    CLIN_NURSE: [
        'BLOOD_REQUEST_VIEW',
        'BLOOD_HANDOVER_EDIT',
        'TRANSFUSION_EDIT',
        'BLOOD_RETURN_VIEW',
        'BLOOD_RETURN_EDIT',
    ],
    SCREENING_DOCTOR: [
        'CAMPAIGN_VIEW',
        'DONORS_VIEW',
        'APPOINTMENTS_VIEW',
        'SURVEY_VIEW',
        'SURVEY_EDIT',
        'SCREENING_VIEW',
        'SCREENING_EDIT',
        'SCREENING_APPROVE',
    ],
    PHLEBOTOMIST: [
        'CAMPAIGN_VIEW',
        'DONORS_VIEW',
        'DONORS_EDIT',
        'APPOINTMENTS_VIEW',
        'APPOINTMENTS_EDIT',
        'APPOINTMENTS_CANCEL',
        'SURVEY_VIEW',
        'SCREENING_VIEW',
        'SCREENING_EDIT',
        'SESSION_VIEW',
        'SESSION_EDIT',
    ],
    INVENTORY_TECH: [
        'CAMPAIGN_VIEW',
        'CAMPAIGN_EDIT',
        'DONORS_VIEW',
        'SESSION_VIEW',
        'INVENTORY_VIEW',
        'INVENTORY_EDIT',
        'DISPOSAL_VIEW',
        'DISPOSAL_EDIT',
        'BLOOD_REQUEST_VIEW',
        'BLOOD_REQUEST_ALL_VIEW',
        'BLOOD_REQUEST_APPROVE',
        'BLOOD_RETURN_VIEW',
        'BLOOD_RETURN_ALL_VIEW',
        'BLOOD_RETURN_APPROVE',
    ],
    LAB_TECH: ['INVENTORY_VIEW', 'LAB_VIEW', 'LAB_EDIT'],
    PROCESSING_TECH: ['INVENTORY_VIEW', 'PROCESSING_VIEW', 'PROCESSING_EDIT'],
    BB_HEAD: [
        'CAMPAIGN_VIEW',
        'INVENTORY_VIEW',
        'INVENTORY_APPROVE',
        'LAB_VIEW',
        'LAB_APPROVE',
        'PROCESSING_VIEW',
        'DISPOSAL_VIEW',
        'DISPOSAL_APPROVE',
        'BLOOD_REQUEST_VIEW',
        'BLOOD_REQUEST_ALL_VIEW',
        'BLOOD_RETURN_VIEW',
        'BLOOD_RETURN_ALL_VIEW',
        'SYSTEM_CONFIG_EDIT',
        'AUDIT_VIEW',
    ],
}

export const MODULE_LABEL_OVERRIDES: Record<string, { name?: string; description?: string }> = {
    SCREENING: { name: 'Khám sàng lọc', description: 'Quản lý khám sàng lọc lâm sàng' },
}

const toRegExp = (pattern: string): RegExp =>
    new RegExp(
        '^' + pattern.replace(/[.+?^${}()|[\]\\]/g, '\\$&').replace(/\*/g, '.*') + '$',
        'i',
    )

/**
 * Trả về tập permissionId theo mẫu của role, hoặc null nếu role chưa có mẫu.
 */
export function resolvePreset(
    roleCode: string,
    permissions: { permissionId: string; permissionCode: string }[],
): Set<string> | null {
    const patterns = ROLE_PRESETS[roleCode]
    if (!patterns) return null

    const include = patterns.filter((p) => !p.startsWith('!')).map(toRegExp)
    const exclude = patterns
        .filter((p) => p.startsWith('!'))
        .map((p) => toRegExp(p.slice(1)))

    const ids = new Set<string>()
    for (const p of permissions) {
        const matched = include.some((r) => r.test(p.permissionCode))
        const excluded = exclude.some((r) => r.test(p.permissionCode))
        if (matched && !excluded) ids.add(p.permissionId)
    }
    return ids
}
