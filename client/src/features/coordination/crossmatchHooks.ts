import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { crossmatchApi } from './crossmatchApi'
import type {
    CreatePatientSampleRequest,
    CrossmatchQueueFilter,
    RecordCrossmatchTestRequest,
    RecordImmunohematologyTestRequest,
} from './crossmatchTypes'

export const CROSSMATCH_QUERY_KEYS = {
    queue: (filter?: CrossmatchQueueFilter) => ['crossmatch', 'queue', filter] as const,
    workspace: (requestId: string | null) => ['crossmatch', 'workspace', requestId] as const,
}

export function useCrossmatchQueue(filter: CrossmatchQueueFilter, options?: { enabled?: boolean }) {
    return useQuery({
        queryKey: CROSSMATCH_QUERY_KEYS.queue(filter),
        queryFn: () => crossmatchApi.getQueue(filter),
        placeholderData: keepPreviousData,
        enabled: options?.enabled ?? true,
    })
}

export function useCrossmatchWorkspace(requestId: string | null) {
    return useQuery({
        queryKey: CROSSMATCH_QUERY_KEYS.workspace(requestId),
        queryFn: () => crossmatchApi.getWorkspace(requestId as string),
        enabled: Boolean(requestId),
    })
}

function useCrossmatchMutation<TVars, TData>(fn: (v: TVars) => Promise<TData>) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: fn,
        onSuccess: () => {
            qc.invalidateQueries({ queryKey: ['crossmatch'] })
            qc.invalidateQueries({ queryKey: ['coordination'] })
            qc.invalidateQueries({ queryKey: ['clinical'] })
        },
    })
}

export const useReceivePatientSample = () =>
    useCrossmatchMutation((b: CreatePatientSampleRequest) => crossmatchApi.receiveSample(b))

export const useRecordImmunohematologyTest = () =>
    useCrossmatchMutation((b: RecordImmunohematologyTestRequest) => crossmatchApi.recordImmunohematology(b))

export const useRecordCrossmatchTest = () =>
    useCrossmatchMutation((b: RecordCrossmatchTestRequest) => crossmatchApi.recordCrossmatch(b))
