import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { PERMISSIONS } from '@/config/permissions'
import { usePermission } from '@/features/auth/usePermission'
import { returnsApi } from './returnsApi'
import type {
    PendingBloodReturnFilter,
    ProcessBloodReturnRequest,
    ReceiveReturnBatchRequest,
    ReturnBatchFilter,
} from './returnsTypes'

export const RETURN_QUERY_KEYS = {
    pending: (filter?: PendingBloodReturnFilter) => ['inventory', 'returns', 'pending', filter] as const,
    batches: (filter?: ReturnBatchFilter) => ['inventory', 'returns', 'batches', filter] as const,
    batchDetail: (batchCode: string) => ['inventory', 'returns', 'batch', batchCode] as const,
}

export function usePendingReturns(
    filter: PendingBloodReturnFilter = { pageNumber: 1, pageSize: 20 },
    options?: { enabled?: boolean },
) {
    const { can } = usePermission()
    const canView = can(PERMISSIONS.BLOOD_RETURN_VIEW) || can(PERMISSIONS.BLOOD_RETURN_APPROVE)

    return useQuery({
        queryKey: RETURN_QUERY_KEYS.pending(filter),
        queryFn: () => returnsApi.pending(filter),
        placeholderData: keepPreviousData,
        enabled: canView && (options?.enabled ?? true),
    })
}

export function useReturnBatches(
    filter: ReturnBatchFilter = { pageNumber: 1, pageSize: 20 },
    options?: { enabled?: boolean },
) {
    const { can } = usePermission()
    const canView = can(PERMISSIONS.BLOOD_RETURN_VIEW) || can(PERMISSIONS.BLOOD_RETURN_APPROVE)

    return useQuery({
        queryKey: RETURN_QUERY_KEYS.batches(filter),
        queryFn: () => returnsApi.getBatches(filter),
        placeholderData: keepPreviousData,
        enabled: canView && (options?.enabled ?? true),
    })
}

export function useReturnBatchByCode(batchCode: string | null, options?: { enabled?: boolean }) {
    const { can } = usePermission()
    const canView = can(PERMISSIONS.BLOOD_RETURN_VIEW) || can(PERMISSIONS.BLOOD_RETURN_APPROVE)
    const validCode = batchCode?.trim() || ''

    return useQuery({
        queryKey: RETURN_QUERY_KEYS.batchDetail(validCode),
        queryFn: () => returnsApi.getBatchByCode(validCode),
        enabled: canView && validCode.length > 0 && (options?.enabled ?? true),
    })
}

export function useReceiveReturnBatch() {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: ({ batchCode, body }: { batchCode: string; body?: ReceiveReturnBatchRequest }) =>
            returnsApi.receiveBatch(batchCode, body),
        onSuccess: (res) => {
            qc.invalidateQueries({ queryKey: ['inventory'] })
            qc.invalidateQueries({ queryKey: ['clinical'] })
            qc.invalidateQueries({ queryKey: RETURN_QUERY_KEYS.batchDetail(res.batchCode) })
        },
    })
}

export function useProcessBloodReturn() {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: ({ returnId, body }: { returnId: string; body: ProcessBloodReturnRequest }) =>
            returnsApi.process(returnId, body),
        onSuccess: () => {
            qc.invalidateQueries({ queryKey: ['inventory'] })
            qc.invalidateQueries({ queryKey: ['clinical'] })
            qc.invalidateQueries({ queryKey: ['coordination'] })
        },
    })
}
