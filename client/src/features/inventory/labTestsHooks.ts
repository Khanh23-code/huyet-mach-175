import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { labTestsApi } from './labTestsApi'
import type {
    ApproveLabTestRequest,
    ConfirmExternalBloodGroupRequest,
    LabQueueQuery,
    RecordLabTestRequest,
} from './labTestsTypes'

export const useLabQueue = (filter: LabQueueQuery, options?: { refetchInterval?: number | false }) =>
    useQuery({
        queryKey: ['inventory', 'lab-queue', filter],
        queryFn: () => labTestsApi.queue(filter),
        placeholderData: keepPreviousData,
        refetchInterval: options?.refetchInterval ?? false,
    })

export const usePendingLabApprovals = (filter: LabQueueQuery, options?: { refetchInterval?: number | false }) =>
    useQuery({
        queryKey: ['inventory', 'lab-pending-approval', filter],
        queryFn: () => labTestsApi.pendingApproval(filter),
        placeholderData: keepPreviousData,
        refetchInterval: options?.refetchInterval ?? false,
    })

export const useExternalPendingRetyping = (
    filter: { search?: string; pageNumber?: number; pageSize?: number },
    options?: { refetchInterval?: number | false },
) =>
    useQuery({
        queryKey: ['inventory', 'external-pending-retyping', filter],
        queryFn: () => labTestsApi.externalPendingRetyping(filter),
        placeholderData: keepPreviousData,
        refetchInterval: options?.refetchInterval ?? false,
    })

export const useRecordLabTest = () => {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (body: RecordLabTestRequest) => labTestsApi.record(body),
        onSuccess: () => qc.invalidateQueries({ queryKey: ['inventory'] }),
    })
}

export const useApproveLabTest = () => {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (p: { testId: string; body: ApproveLabTestRequest }) => labTestsApi.approve(p.testId, p.body),
        onSuccess: () => qc.invalidateQueries({ queryKey: ['inventory'] }),
    })
}

export const useConfirmExternalBloodGroup = () => {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (p: { bagId: string; body: ConfirmExternalBloodGroupRequest }) =>
            labTestsApi.confirmExternalBloodGroup(p.bagId, p.body),
        onSuccess: () => qc.invalidateQueries({ queryKey: ['inventory'] }),
    })
}
