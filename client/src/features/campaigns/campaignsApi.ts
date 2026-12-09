import { axiosClient } from '@/services/axiosClient'
import type {
    ApproveCampaignRequest,
    CampaignDetail,
    CampaignFilterQuery,
    CampaignListItem,
    CampaignStatus,
    CampaignSummary,
    CreateCampaignRequest,
    DonorImportResult,
    PagedResult,
    UpdateCampaignRequest,
} from './types'

export const campaignsApi = {
    list: (params?: CampaignFilterQuery) =>
        axiosClient.get<PagedResult<CampaignListItem>>('/api/campaigns', { params }).then((r) => r.data),

    mine: (params?: CampaignFilterQuery) =>
        axiosClient.get<PagedResult<CampaignListItem>>('/api/campaigns/mine', { params }).then((r) => r.data),

    get: (id: string) =>
        axiosClient.get<CampaignDetail>(`/api/campaigns/${id}`).then((r) => r.data),

    summary: (id: string) =>
        axiosClient.get<CampaignSummary>(`/api/campaigns/${id}/summary`).then((r) => r.data),

    downloadTemplate: async (id: string) => {
        const response = await axiosClient.get(`/api/campaigns/${id}/donors/import-template`, {
            responseType: 'blob',
        })
        const url = window.URL.createObjectURL(new Blob([response.data]))
        const link = document.createElement('a')
        link.href = url
        link.setAttribute('download', `Mau_Danh_Sach_Hien_Mau_Campaign_${id}.xlsx`)
        document.body.appendChild(link)
        link.click()
        link.remove()
        window.URL.revokeObjectURL(url)
    },

    importDonors: (id: string, file: File) => {
        const formData = new FormData()
        formData.append('file', file)
        return axiosClient
            .post<DonorImportResult>(`/api/campaigns/${id}/donors/import`, formData, {
                headers: { 'Content-Type': 'multipart/form-data' },
            })
            .then((r) => r.data)
    },

    create: (body: CreateCampaignRequest) =>
        axiosClient.post<CampaignDetail>('/api/campaigns', body).then((r) => r.data),

    update: (id: string, body: UpdateCampaignRequest) =>
        axiosClient.put<CampaignDetail>(`/api/campaigns/${id}`, body).then((r) => r.data),

    submitApproval: (id: string) =>
        axiosClient.patch<CampaignDetail>(`/api/campaigns/${id}/submit-approval`).then((r) => r.data),

    approve: (id: string, body: ApproveCampaignRequest) =>
        axiosClient.patch<CampaignDetail>(`/api/campaigns/${id}/approval`, body).then((r) => r.data),

    updateStatus: (id: string, status: CampaignStatus) =>
        axiosClient
            .patch<CampaignDetail>(`/api/campaigns/${id}/status`, { status })
            .then((r) => r.data),

    cancel: (id: string, reason: string) =>
        axiosClient
            .patch<CampaignDetail>(`/api/campaigns/${id}/cancel`, { reason })
            .then((r) => r.data),

    delete: (id: string) =>
        axiosClient.delete<void>(`/api/campaigns/${id}`).then((r) => r.data),
}