import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { auditApi } from './auditApi'
import type { AuditLogFilter, BagStatusAuditFilter } from './types'

export const AUDIT_QUERY_KEYS = {
    systemLogs: (filter: AuditLogFilter) => ['audit', 'system', filter] as const,
    tables: () => ['audit', 'tables'] as const,
    bagStatusLogs: (filter: BagStatusAuditFilter) => ['audit', 'bloodBags', filter] as const,
}

export function useSystemAuditLogs(filter: AuditLogFilter) {
    return useQuery({
        queryKey: AUDIT_QUERY_KEYS.systemLogs(filter),
        queryFn: () => auditApi.getSystemLogs(filter),
        placeholderData: keepPreviousData,
    })
}

export function useAuditTableNames() {
    return useQuery({
        queryKey: AUDIT_QUERY_KEYS.tables(),
        queryFn: () => auditApi.getTableNames(),
        staleTime: 5 * 60_000,
    })
}

export function useBagStatusAuditLogs(filter: BagStatusAuditFilter) {
    return useQuery({
        queryKey: AUDIT_QUERY_KEYS.bagStatusLogs(filter),
        queryFn: () => auditApi.getBagStatusLogs(filter),
        placeholderData: keepPreviousData,
    })
}
