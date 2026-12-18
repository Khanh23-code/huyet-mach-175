import { axiosClient } from '@/services/axiosClient'
import type { PagedResult } from '@/shared/types/api'
import type {
    BloodBagLite,
    ComponentTypeOption,
    ProcessingQueueItem,
    ProcessingQueueQuery,
    ReceiveBloodBagRequest,
    ReceiveBloodBagResponse,
    RegisterExternalRequest,
    RegisterExternalResponse,
    SeparateRequest,
    SeparateResponse,
    StorageLocation,
} from './types'

const LOCATION_PAGE_SIZE = 100

export const inventoryApi = {
    storageLocations: async (): Promise<PagedResult<StorageLocation>> => {
        const first = await axiosClient
            .get<PagedResult<StorageLocation>>('/api/inventory/storage-locations', {
                params: { availableOnly: true, pageNumber: 1, pageSize: LOCATION_PAGE_SIZE },
            })
            .then((r) => r.data)

        if (first.totalCount <= first.items.length) {
            return first
        }

        const totalPages = Math.ceil(first.totalCount / LOCATION_PAGE_SIZE)
        const remaining = await Promise.all(
            Array.from({ length: totalPages - 1 }, (_, i) =>
                axiosClient
                    .get<PagedResult<StorageLocation>>('/api/inventory/storage-locations', {
                        params: { availableOnly: true, pageNumber: i + 2, pageSize: LOCATION_PAGE_SIZE },
                    })
                    .then((r) => r.data.items),
            ),
        )

        return {
            ...first,
            items: [...first.items, ...remaining.flat()],
            pageSize: first.totalCount,
        }
    },

    searchBags: (params: { search: string; pageNumber?: number; pageSize?: number }) =>
        axiosClient.get<PagedResult<BloodBagLite>>('/api/blood-bags', { params }).then((r) => r.data),

    receiveBag: (body: ReceiveBloodBagRequest) =>
        axiosClient.post<ReceiveBloodBagResponse>('/api/blood-bags/receive', body).then((r) => r.data),

    registerExternal: (body: RegisterExternalRequest) =>
        axiosClient.post<RegisterExternalResponse>('/api/blood-bags/external', body).then((r) => r.data),

    processingQueue: (params?: ProcessingQueueQuery) =>
        axiosClient
            .get<PagedResult<ProcessingQueueItem>>('/api/blood-processing/queue', { params })
            .then((r) => r.data),

    componentTypes: () =>
        axiosClient.get<ComponentTypeOption[]>('/api/inventory/blood-component-types').then((r) => r.data),

    separate: (body: SeparateRequest) =>
        axiosClient.post<SeparateResponse>('/api/blood-processing/separate', body).then((r) => r.data),
}