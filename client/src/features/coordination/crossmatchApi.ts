import { axiosClient } from '@/services/axiosClient'
import type { PagedResult } from '@/shared/types/api'
import type {
    CreatePatientSampleRequest,
    CrossmatchQueueFilter,
    CrossmatchQueueItemDto,
    CrossmatchTestDto,
    CrossmatchWorkspaceDto,
    PatientBloodSampleDto,
    PatientImmunohematologyTestDto,
    RecordCrossmatchTestRequest,
    RecordImmunohematologyTestRequest,
} from './crossmatchTypes'

const base = '/api/crossmatch'

export const crossmatchApi = {
    getQueue: (params?: CrossmatchQueueFilter) =>
        axiosClient.get<PagedResult<CrossmatchQueueItemDto>>(`${base}/queue`, { params }).then((r) => r.data),

    getWorkspace: (requestId: string) =>
        axiosClient.get<CrossmatchWorkspaceDto>(`${base}/requests/${requestId}`).then((r) => r.data),

    receiveSample: (body: CreatePatientSampleRequest) =>
        axiosClient.post<PatientBloodSampleDto>(`${base}/samples`, body).then((r) => r.data),

    recordImmunohematology: (body: RecordImmunohematologyTestRequest) =>
        axiosClient
            .post<PatientImmunohematologyTestDto>(`${base}/immunohematology`, body)
            .then((r) => r.data),

    recordCrossmatch: (body: RecordCrossmatchTestRequest) =>
        axiosClient.post<CrossmatchTestDto>(`${base}/tests`, body).then((r) => r.data),
}
