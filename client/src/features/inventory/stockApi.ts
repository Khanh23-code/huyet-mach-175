import { axiosClient } from '@/services/axiosClient'
import type { PagedResult } from '@/shared/types/api'
import type {
    ColdChainExcursionIncident,
    QuarantineExcursionRequest,
    RecordStorageTemperatureRequest,
    ResolveColdChainIncidentRequest,
    StorageLocation,
    StorageTemperatureLog,
} from './types'
import type {
    BagQuery, BagScan, BloodBag, BloodComponentTypeConfig, CloseStockCountSessionRequest,
    CreateStockCountSessionRequest, ExpiringQuery, ExpiringSoonBag, InventorySummary,
    LocationQuery, RelocateRequest, RelocateResponse, ScanStockCountBarcodeRequest,
    ScanStockCountResult, StatusLogsResponse, StockCountSessionDetail, StockCountSessionSummary,
    StorageLocationInput, TransitionRequest, TransitionResponse, UpdateBloodComponentTypeRequest,
} from './stockTypes'

export const stockApi = {
    summary: (params?: { storageLocationId?: string }) =>
        axiosClient.get<InventorySummary>('/api/inventory/summary', { params }).then((r) => r.data),

    expiringSoon: (params: ExpiringQuery) =>
        axiosClient.get<PagedResult<ExpiringSoonBag>>('/api/inventory/expiring-soon', { params }).then((r) => r.data),

    bags: (params: BagQuery) =>
        axiosClient.get<PagedResult<BloodBag>>('/api/blood-bags', { params }).then((r) => r.data),

    relocate: (bagId: string, body: RelocateRequest) =>
        axiosClient.put<RelocateResponse>(`/api/inventory/bags/${bagId}/storage-location`, body).then((r) => r.data),

    scan: (barcode: string) =>
        axiosClient.get<BagScan>(`/api/blood-bags/scan/${encodeURIComponent(barcode)}`).then((r) => r.data),

    transition: (body: TransitionRequest) =>
        axiosClient.post<TransitionResponse>('/api/blood-bags/transition-status', body).then((r) => r.data),

    recentLogs: (limit: number) =>
        axiosClient.get<StatusLogsResponse>('/api/blood-bags/audit-logs/recent', { params: { limit } }).then((r) => r.data),
}

export const locationsApi = {
    list: (params: LocationQuery) =>
        axiosClient.get<PagedResult<StorageLocation>>('/api/inventory/storage-locations', { params }).then((r) => r.data),

    create: (body: StorageLocationInput) =>
        axiosClient.post<StorageLocation>('/api/inventory/storage-locations', body).then((r) => r.data),

    update: (id: string, body: StorageLocationInput) =>
        axiosClient.put<StorageLocation>(`/api/inventory/storage-locations/${id}`, body).then((r) => r.data),

    remove: (id: string) => axiosClient.delete(`/api/inventory/storage-locations/${id}`).then(() => undefined),

    temperatureLogs: (id: string, limit = 50) =>
        axiosClient
            .get<StorageTemperatureLog[]>(`/api/inventory/storage-locations/${id}/temperature-logs`, {
                params: { limit },
            })
            .then((r) => r.data),

    recordTemperature: (id: string, body: RecordStorageTemperatureRequest) =>
        axiosClient
            .post<StorageTemperatureLog>(`/api/inventory/storage-locations/${id}/temperature-logs`, body)
            .then((r) => r.data),

    quarantineExcursion: (id: string, body: QuarantineExcursionRequest) =>
        axiosClient
            .post<ColdChainExcursionIncident>(`/api/inventory/storage-locations/${id}/quarantine-excursion`, body)
            .then((r) => r.data),

    coldChainIncidents: (params?: { locationId?: string; status?: string }) =>
        axiosClient
            .get<ColdChainExcursionIncident[]>('/api/inventory/storage-locations/cold-chain-incidents', { params })
            .then((r) => r.data),

    resolveColdChainIncident: (incidentId: string, body: ResolveColdChainIncidentRequest) =>
        axiosClient
            .post<ColdChainExcursionIncident>(
                `/api/inventory/storage-locations/cold-chain-incidents/${incidentId}/resolve`,
                body,
            )
            .then((r) => r.data),
}

export const componentTypesConfigApi = {
    list: () =>
        axiosClient.get<BloodComponentTypeConfig[]>('/api/inventory/blood-component-types').then((r) => r.data),

    getById: (id: string) =>
        axiosClient.get<BloodComponentTypeConfig>(`/api/inventory/blood-component-types/${id}`).then((r) => r.data),

    update: (id: string, body: UpdateBloodComponentTypeRequest) =>
        axiosClient
            .put<BloodComponentTypeConfig>(`/api/inventory/blood-component-types/${id}`, body)
            .then((r) => r.data),
}

export const stockCountsApi = {
    list: (params?: { locationId?: string; status?: string; pageNumber?: number; pageSize?: number }) =>
        axiosClient
            .get<PagedResult<StockCountSessionSummary>>('/api/inventory/stock-counts', { params })
            .then((r) => r.data),

    getById: (id: string) =>
        axiosClient.get<StockCountSessionDetail>(`/api/inventory/stock-counts/${id}`).then((r) => r.data),

    create: (body: CreateStockCountSessionRequest) =>
        axiosClient.post<StockCountSessionDetail>('/api/inventory/stock-counts', body).then((r) => r.data),

    scan: (id: string, body: ScanStockCountBarcodeRequest) =>
        axiosClient.post<ScanStockCountResult>(`/api/inventory/stock-counts/${id}/scan`, body).then((r) => r.data),

    removeItem: (id: string, itemId: string) =>
        axiosClient
            .delete<StockCountSessionDetail>(`/api/inventory/stock-counts/${id}/items/${itemId}`)
            .then((r) => r.data),

    complete: (id: string, body: CloseStockCountSessionRequest) =>
        axiosClient.post<StockCountSessionDetail>(`/api/inventory/stock-counts/${id}/complete`, body).then((r) => r.data),

    cancel: (id: string, body: CloseStockCountSessionRequest) =>
        axiosClient.post<StockCountSessionDetail>(`/api/inventory/stock-counts/${id}/cancel`, body).then((r) => r.data),
}