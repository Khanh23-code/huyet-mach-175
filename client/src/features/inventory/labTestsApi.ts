import { axiosClient } from '@/services/axiosClient'
import type { PagedResult } from '@/shared/types/api'
import type {
    ApproveLabTestRequest,
    ConfirmExternalBloodGroupRequest,
    ConfirmExternalBloodGroupResponse,
    ExternalPendingRetypingItem,
    LabQueueItem,
    LabQueueQuery,
    LabTestResult,
    RecordLabTestRequest,
} from './labTestsTypes'

export const labTestsApi = {
    queue: (params?: LabQueueQuery) =>
        axiosClient.get<PagedResult<LabQueueItem>>('/api/lab-tests/queue', { params }).then((r) => r.data),

    pendingApproval: (params?: LabQueueQuery) =>
        axiosClient
            .get<PagedResult<LabTestResult>>('/api/lab-tests/pending-approval', { params })
            .then((r) => r.data),

    record: (body: RecordLabTestRequest) =>
        axiosClient.post<LabTestResult>('/api/lab-tests', body).then((r) => r.data),

    approve: (testId: string, body: ApproveLabTestRequest) =>
        axiosClient.post<LabTestResult>(`/api/lab-tests/${testId}/approve`, body).then((r) => r.data),

    byBag: (identifier: string) =>
        axiosClient
            .get<LabTestResult>(`/api/lab-tests/bag/${encodeURIComponent(identifier)}`)
            .then((r) => r.data),

    externalPendingRetyping: (params?: { search?: string; pageNumber?: number; pageSize?: number }) =>
        axiosClient
            .get<PagedResult<ExternalPendingRetypingItem>>('/api/blood-bags/external/pending-retyping', { params })
            .then((r) => r.data),

    confirmExternalBloodGroup: (bagId: string, body: ConfirmExternalBloodGroupRequest) =>
        axiosClient
            .post<ConfirmExternalBloodGroupResponse>(`/api/blood-bags/${bagId}/confirmatory-typing`, body)
            .then((r) => r.data),
}
