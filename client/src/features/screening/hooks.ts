import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { screeningApi } from './screeningApi'
import type { ScreeningQueueQuery, UpdateClinicalRequest, UpdateRapidTestRequest } from './types'

interface QueueOptions {
    enabled?: boolean
    refetchInterval?: number | false
}

export const useScreeningQueue = (filter: ScreeningQueueQuery, options?: QueueOptions) =>
    useQuery({
        queryKey: ['screening', 'queue', filter],
        queryFn: () => screeningApi.queue(filter),
        placeholderData: keepPreviousData,
        enabled: options?.enabled ?? true,
        refetchInterval: options?.refetchInterval ?? false,
    })

export const useSurveyDetail = (appointmentId: string | null, enabled = true) =>
    useQuery({
        queryKey: ['screening', 'detail', appointmentId],
        queryFn: () => screeningApi.detail(appointmentId as string),
        enabled: enabled && Boolean(appointmentId),
    })

export const useSaveRapidTest = () => {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: ({ appointmentId, body }: { appointmentId: string; body: UpdateRapidTestRequest }) =>
            screeningApi.saveRapidTest(appointmentId, body),
        onSuccess: async () => {
            await qc.invalidateQueries({ queryKey: ['screening'] })
        },
    })
}

export const useSaveClinical = () => {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: ({ appointmentId, body }: { appointmentId: string; body: UpdateClinicalRequest }) =>
            screeningApi.saveClinical(appointmentId, body),
        onSuccess: async () => {
            await Promise.all([
                qc.invalidateQueries({ queryKey: ['screening'] }),
                qc.invalidateQueries({ queryKey: ['appointments'] }),
                qc.invalidateQueries({ queryKey: ['sessions'] }),
                qc.invalidateQueries({ queryKey: ['donors'] }),
            ])
        },
    })
}