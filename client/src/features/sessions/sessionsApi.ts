import { axiosClient } from '@/services/axiosClient'
import type { PagedResult } from '@/shared/types/api'
import type {
    BagLot,
    CollectionResponse,
    CreateBagLotRequest,
    CreateTransportHandoverRequest,
    EligibleTransportSession,
    PostDonationRequest,
    ReceiveTransportHandoverRequest,
    SessionDetail,
    SessionQueueItem,
    SessionQueueQuery,
    StartCollectionResponse,
    TransportHandover,
    UpdateCollectionRequest,
} from './types'

export const sessionsApi = {
    queue: (params?: SessionQueueQuery) =>
        axiosClient
            .get<PagedResult<SessionQueueItem>>('/api/donation-sessions', { params })
            .then((r) => r.data),

    detail: (sessionId: string) =>
        axiosClient.get<SessionDetail>(`/api/donation-sessions/${sessionId}`).then((r) => r.data),

    start: (sessionId: string, bagLotId?: string) =>
        axiosClient
            .post<StartCollectionResponse>(`/api/donation-sessions/${sessionId}/start`, { bagLotId })
            .then((r) => r.data),

    verifySampleTube: (sessionId: string, scannedBarcode: string) =>
        axiosClient
            .post<SessionDetail>(`/api/donation-sessions/${sessionId}/verify-sample-tube`, { scannedBarcode })
            .then((r) => r.data),

    complete: (sessionId: string, body: UpdateCollectionRequest) =>
        axiosClient
            .put<CollectionResponse>(`/api/donation-sessions/${sessionId}/collection`, body)
            .then((r) => r.data),

    updatePostDonation: (sessionId: string, body: PostDonationRequest) =>
        axiosClient
            .put<SessionDetail>(`/api/donation-sessions/${sessionId}/post-donation`, body)
            .then((r) => r.data),
}

export const bagLotsApi = {
    list: (params?: { activeOnly?: boolean; includeExpired?: boolean; search?: string }) =>
        axiosClient.get<BagLot[]>('/api/bag-lots', { params }).then((r) => r.data),

    create: (body: CreateBagLotRequest) =>
        axiosClient.post<BagLot>('/api/bag-lots', body).then((r) => r.data),

    updateStatus: (bagLotId: string, isActive: boolean) =>
        axiosClient.patch<BagLot>(`/api/bag-lots/${bagLotId}/status`, { isActive }).then((r) => r.data),
}

export const transportHandoversApi = {
    eligibleSessions: (params?: { campaignId?: string; date?: string }) =>
        axiosClient
            .get<EligibleTransportSession[]>('/api/transport-handovers/eligible-sessions', { params })
            .then((r) => r.data),

    list: (params?: { campaignId?: string; status?: string; date?: string }) =>
        axiosClient.get<TransportHandover[]>('/api/transport-handovers', { params }).then((r) => r.data),

    create: (body: CreateTransportHandoverRequest) =>
        axiosClient.post<TransportHandover>('/api/transport-handovers', body).then((r) => r.data),

    receive: (handoverId: string, body: ReceiveTransportHandoverRequest) =>
        axiosClient
            .post<TransportHandover>(`/api/transport-handovers/${handoverId}/receive`, body)
            .then((r) => r.data),
}
