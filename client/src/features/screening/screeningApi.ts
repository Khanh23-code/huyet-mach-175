import { axiosClient } from '@/services/axiosClient'
import type { PagedResult } from '@/shared/types/api'
import type {
    ClinicalScreeningResponse,
    ScreeningQueueItem,
    ScreeningQueueQuery,
    SurveyDetail,
    UpdateClinicalRequest,
    UpdateRapidTestRequest,
} from './types'

export const screeningApi = {
    /** Hàng chờ sàng lọc: lịch hẹn CHECKED_IN trong ngày, FIFO theo giờ check-in. */
    queue: (params?: ScreeningQueueQuery) =>
        axiosClient
            .get<PagedResult<ScreeningQueueItem>>('/api/surveys/queue', { params })
            .then((r) => r.data),

    detail: (appointmentId: string) =>
        axiosClient
            .get<SurveyDetail>(`/api/surveys/appointment/${appointmentId}`)
            .then((r) => r.data),

    saveRapidTest: (appointmentId: string, body: UpdateRapidTestRequest) =>
        axiosClient
            .put<SurveyDetail>(`/api/surveys/appointment/${appointmentId}/rapid-test`, body)
            .then((r) => r.data),

    saveClinical: (appointmentId: string, body: UpdateClinicalRequest) =>
        axiosClient
            .put<ClinicalScreeningResponse>(`/api/surveys/appointment/${appointmentId}/clinical`, body)
            .then((r) => r.data),
}