import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { campaignsApi } from './campaignsApi'
import type {
    ApproveCampaignRequest,
    CampaignFilterQuery,
    CampaignStatus,
    CreateCampaignRequest,
    UpdateCampaignRequest,
} from './types'

export const useCampaigns = (filter?: CampaignFilterQuery) =>
    useQuery({
        queryKey: ['campaigns', 'list', filter],
        queryFn: () => campaignsApi.list(filter),
        placeholderData: keepPreviousData,
    })

export const useMyCampaigns = (filter?: CampaignFilterQuery) =>
    useQuery({
        queryKey: ['campaigns', 'mine', filter],
        queryFn: () => campaignsApi.mine(filter),
        placeholderData: keepPreviousData,
    })

export const useCampaignDetail = (id: string | null) =>
    useQuery({
        queryKey: ['campaigns', 'detail', id],
        queryFn: () => campaignsApi.get(id as string),
        enabled: Boolean(id),
    })

export const useCampaignSummary = (id: string | null) =>
    useQuery({
        queryKey: ['campaigns', 'summary', id],
        queryFn: () => campaignsApi.summary(id as string),
        enabled: Boolean(id),
    })

export const usePendingCampaigns = (enabled = true, pageNumber = 1, pageSize = 10) =>
    useQuery({
        queryKey: ['campaigns', 'pending', pageNumber, pageSize],
        queryFn: () => campaignsApi.list({ status: 'PENDING_APPROVAL', pageNumber, pageSize }),
        placeholderData: keepPreviousData,
        enabled,
    })

export const useCreateCampaign = () => {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (body: CreateCampaignRequest) => campaignsApi.create(body),
        onSuccess: async () => {
            await qc.invalidateQueries({ queryKey: ['campaigns'] })
        },
    })
}

export const useUpdateCampaign = () => {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: ({ id, body }: { id: string; body: UpdateCampaignRequest }) =>
            campaignsApi.update(id, body),
        onSuccess: async (_, variables) => {
            await Promise.all([
                qc.invalidateQueries({ queryKey: ['campaigns'] }),
                qc.invalidateQueries({ queryKey: ['campaigns', 'detail', variables.id] }),
                qc.invalidateQueries({ queryKey: ['campaigns', 'summary', variables.id] }),
            ])
        },
    })
}

export const useSubmitApproval = () => {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (id: string) => campaignsApi.submitApproval(id),
        onSuccess: async (_, id) => {
            await Promise.all([
                qc.invalidateQueries({ queryKey: ['campaigns'] }),
                qc.invalidateQueries({ queryKey: ['campaigns', 'detail', id] }),
                qc.invalidateQueries({ queryKey: ['campaigns', 'summary', id] }),
            ])
        },
    })
}

export const useApproveCampaign = () => {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: ({ id, body }: { id: string; body: ApproveCampaignRequest }) =>
            campaignsApi.approve(id, body),
        onSuccess: async (_, variables) => {
            await Promise.all([
                qc.invalidateQueries({ queryKey: ['campaigns'] }),
                qc.invalidateQueries({ queryKey: ['campaigns', 'detail', variables.id] }),
                qc.invalidateQueries({ queryKey: ['campaigns', 'summary', variables.id] }),
            ])
        },
    })
}

export const useUpdateCampaignStatus = () => {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: ({ id, status }: { id: string; status: CampaignStatus }) =>
            campaignsApi.updateStatus(id, status),
        onSuccess: async (_, variables) => {
            await Promise.all([
                qc.invalidateQueries({ queryKey: ['campaigns'] }),
                qc.invalidateQueries({ queryKey: ['campaigns', 'detail', variables.id] }),
                qc.invalidateQueries({ queryKey: ['campaigns', 'summary', variables.id] }),
            ])
        },
    })
}

export const useCancelCampaign = () => {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: ({ id, reason }: { id: string; reason: string }) =>
            campaignsApi.cancel(id, reason),
        onSuccess: async (_, variables) => {
            await Promise.all([
                qc.invalidateQueries({ queryKey: ['campaigns'] }),
                qc.invalidateQueries({ queryKey: ['campaigns', 'detail', variables.id] }),
                qc.invalidateQueries({ queryKey: ['campaigns', 'summary', variables.id] }),
            ])
        },
    })
}

export const useDeleteCampaign = () => {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (id: string) => campaignsApi.delete(id),
        onSuccess: async () => {
            await qc.invalidateQueries({ queryKey: ['campaigns'] })
        },
    })
}

export const useImportDonors = () => {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: ({ campaignId, file }: { campaignId: string; file: File }) =>
            campaignsApi.importDonors(campaignId, file),
        onSuccess: async (_, variables) => {
            await Promise.all([
                qc.invalidateQueries({ queryKey: ['campaigns'] }),
                qc.invalidateQueries({ queryKey: ['campaigns', 'detail', variables.campaignId] }),
                qc.invalidateQueries({ queryKey: ['campaigns', 'summary', variables.campaignId] }),
                qc.invalidateQueries({ queryKey: ['appointments'] }),
            ])
        },
    })
}