import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { bagLotsApi, sessionsApi, transportHandoversApi } from './sessionsApi'
import type {
    CreateBagLotRequest,
    CreateTransportHandoverRequest,
    PostDonationRequest,
    ReceiveTransportHandoverRequest,
    SessionQueueQuery,
    UpdateCollectionRequest,
} from './types'

interface QueueOptions {
    enabled?: boolean
    refetchInterval?: number | false
}

export const useSessionQueue = (filter: SessionQueueQuery, options?: QueueOptions) =>
    useQuery({
        queryKey: ['sessions', 'queue', filter],
        queryFn: () => sessionsApi.queue(filter),
        placeholderData: keepPreviousData,
        enabled: options?.enabled ?? true,
        refetchInterval: options?.refetchInterval ?? false,
    })

export const useSessionDetail = (sessionId: string | null) =>
    useQuery({
        queryKey: ['sessions', 'detail', sessionId],
        queryFn: () => sessionsApi.detail(sessionId as string),
        enabled: Boolean(sessionId),
    })

export const useStartCollection = () => {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: ({ sessionId, bagLotId }: { sessionId: string; bagLotId?: string }) =>
            sessionsApi.start(sessionId, bagLotId),
        onSuccess: () => {
            void qc.invalidateQueries({ queryKey: ['sessions'] })
            void qc.invalidateQueries({ queryKey: ['bag-lots'] })
        },
    })
}

export const useVerifySampleTube = () => {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: ({ sessionId, scannedBarcode }: { sessionId: string; scannedBarcode: string }) =>
            sessionsApi.verifySampleTube(sessionId, scannedBarcode),
        onSuccess: () => qc.invalidateQueries({ queryKey: ['sessions'] }),
    })
}

export const useCompleteCollection = () => {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: ({ sessionId, body }: { sessionId: string; body: UpdateCollectionRequest }) =>
            sessionsApi.complete(sessionId, body),
        onSuccess: () => {
            void qc.invalidateQueries({ queryKey: ['sessions'] })
            void qc.invalidateQueries({ queryKey: ['transport-handovers'] })
        },
    })
}

export const useUpdatePostDonation = () => {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: ({ sessionId, body }: { sessionId: string; body: PostDonationRequest }) =>
            sessionsApi.updatePostDonation(sessionId, body),
        onSuccess: () => qc.invalidateQueries({ queryKey: ['sessions'] }),
    })
}

export const useBagLots = (params?: { activeOnly?: boolean; includeExpired?: boolean; search?: string }) =>
    useQuery({
        queryKey: ['bag-lots', params],
        queryFn: () => bagLotsApi.list(params),
    })

export const useCreateBagLot = () => {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (body: CreateBagLotRequest) => bagLotsApi.create(body),
        onSuccess: () => qc.invalidateQueries({ queryKey: ['bag-lots'] }),
    })
}

export const useToggleBagLotStatus = () => {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: ({ bagLotId, isActive }: { bagLotId: string; isActive: boolean }) =>
            bagLotsApi.updateStatus(bagLotId, isActive),
        onSuccess: () => qc.invalidateQueries({ queryKey: ['bag-lots'] }),
    })
}

export const useEligibleTransportSessions = (params?: { campaignId?: string; date?: string }, enabled = true) =>
    useQuery({
        queryKey: ['transport-handovers', 'eligible', params],
        queryFn: () => transportHandoversApi.eligibleSessions(params),
        enabled,
    })

export const useTransportHandovers = (params?: { campaignId?: string; status?: string; date?: string }, enabled = true) =>
    useQuery({
        queryKey: ['transport-handovers', 'list', params],
        queryFn: () => transportHandoversApi.list(params),
        enabled,
    })

export const useCreateTransportHandover = () => {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (body: CreateTransportHandoverRequest) => transportHandoversApi.create(body),
        onSuccess: () => {
            void qc.invalidateQueries({ queryKey: ['transport-handovers'] })
            void qc.invalidateQueries({ queryKey: ['sessions'] })
        },
    })
}

export const useReceiveTransportHandover = () => {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: ({ handoverId, body }: { handoverId: string; body: ReceiveTransportHandoverRequest }) =>
            transportHandoversApi.receive(handoverId, body),
        onSuccess: () => qc.invalidateQueries({ queryKey: ['transport-handovers'] }),
    })
}
