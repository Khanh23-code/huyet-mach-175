import { axiosClient } from '@/services/axiosClient'
import type { PagedResult } from '@/shared/types/api'
import type {
    AuditLogFilter,
    AuditLogItem,
    BagStatusAuditFilter,
    BagStatusAuditItem,
} from './types'

export const auditApi = {
    getSystemLogs: (params?: AuditLogFilter) =>
        axiosClient
            .get<PagedResult<AuditLogItem>>('/api/audit-logs', { params })
            .then((r) => r.data),

    getTableNames: () =>
        axiosClient
            .get<string[]>('/api/audit-logs/tables')
            .then((r) => r.data),

    exportSystemLogsCsv: (params?: AuditLogFilter) =>
        axiosClient
            .get<Blob>('/api/audit-logs/export', { params, responseType: 'blob' })
            .then((r) => r.data),

    getBagStatusLogs: (params?: BagStatusAuditFilter) =>
        axiosClient
            .get<PagedResult<BagStatusAuditItem>>('/api/audit-logs/blood-bags', { params })
            .then((r) => r.data),
}
