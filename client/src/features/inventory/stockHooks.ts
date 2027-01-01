import { useCallback, useState } from 'react'
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { parseApiError } from '@/services/apiError'
import { componentTypesConfigApi, locationsApi, stockApi, stockCountsApi } from './stockApi'
import {
    acquireOfflineSyncLock,
    isOfflineExpired,
    markOfflineError,
    releaseOfflineSyncLock,
    removeOffline,
    toRequest,
    useOfflineQueue,
} from './offlineQueue'
import { isNetworkError } from '@/shared/utils/network'
import type {
    QuarantineExcursionRequest,
    RecordStorageTemperatureRequest,
    ResolveColdChainIncidentRequest,
} from './types'
import type {
    BagQuery, CloseStockCountSessionRequest, CreateStockCountSessionRequest, ExpiringQuery,
    LocationQuery, OfflineTransition, RelocateRequest, ScanStockCountBarcodeRequest,
    StorageLocationInput, TransitionRequest, UpdateBloodComponentTypeRequest,
} from './stockTypes'

// Mọi key nằm dưới ['inventory', ...] để mutation cũ/mới invalidate chung.

export const useInventorySummary = () =>
    useQuery({ queryKey: ['inventory', 'summary'], queryFn: () => stockApi.summary(), staleTime: 30_000 })

export const useBags = (params: BagQuery, enabled = true) =>
    useQuery({
        queryKey: ['inventory', 'bags', params],
        queryFn: () => stockApi.bags(params),
        placeholderData: keepPreviousData,
        enabled,
    })

export const useExpiringSoon = (params: ExpiringQuery, refetchMs?: number) =>
    useQuery({
        queryKey: ['inventory', 'expiring', params],
        queryFn: () => stockApi.expiringSoon(params),
        placeholderData: keepPreviousData,
        refetchInterval: refetchMs ?? false,
        staleTime: 0, // luôn lấy mới khi vào lại trang
    })

/** Danh sách tủ cho trang quản lý (khác useStorageLocations chỉ lấy tủ còn chỗ). */
export const useManagedLocations = (params: LocationQuery) =>
    useQuery({
        queryKey: ['inventory', 'locations', 'managed', params],
        queryFn: () => locationsApi.list(params),
        placeholderData: keepPreviousData,
    })

export const useRecentLogs = (limit: number, enabled = true) =>
    useQuery({
        queryKey: ['inventory', 'status-logs', limit],
        queryFn: () => stockApi.recentLogs(limit),
        refetchInterval: enabled ? 30_000 : false,
        enabled,
    })

const useInvalidate = () => {
    const qc = useQueryClient()
    return () => qc.invalidateQueries({ queryKey: ['inventory'] })
}

export const useCreateLocation = () => {
    const done = useInvalidate()
    return useMutation({ mutationFn: (b: StorageLocationInput) => locationsApi.create(b), onSuccess: done })
}

export const useUpdateLocation = () => {
    const done = useInvalidate()
    return useMutation({
        mutationFn: (p: { id: string; body: StorageLocationInput }) => locationsApi.update(p.id, p.body),
        onSuccess: done,
    })
}

export const useDeleteLocation = () => {
    const done = useInvalidate()
    return useMutation({ mutationFn: (id: string) => locationsApi.remove(id), onSuccess: done })
}

export const useTemperatureLogs = (locationId: string | null, limit = 50) =>
    useQuery({
        queryKey: ['inventory', 'temperature-logs', locationId, limit],
        queryFn: () => locationsApi.temperatureLogs(locationId as string, limit),
        enabled: Boolean(locationId),
    })

export const useRecordTemperature = () => {
    const done = useInvalidate()
    return useMutation({
        mutationFn: (p: { locationId: string; body: RecordStorageTemperatureRequest }) =>
            locationsApi.recordTemperature(p.locationId, p.body),
        onSuccess: done,
    })
}

export const useQuarantineExcursion = () => {
    const done = useInvalidate()
    return useMutation({
        mutationFn: (p: { locationId: string; body: QuarantineExcursionRequest }) =>
            locationsApi.quarantineExcursion(p.locationId, p.body),
        onSuccess: done,
    })
}

export const useColdChainIncidents = (params?: { locationId?: string; status?: string }) =>
    useQuery({
        queryKey: ['inventory', 'cold-chain-incidents', params],
        queryFn: () => locationsApi.coldChainIncidents(params),
    })

export const useResolveColdChainIncident = () => {
    const done = useInvalidate()
    return useMutation({
        mutationFn: (p: { incidentId: string; body: ResolveColdChainIncidentRequest }) =>
            locationsApi.resolveColdChainIncident(p.incidentId, p.body),
        onSuccess: done,
    })
}

export const useBloodComponentTypesConfig = () =>
    useQuery({
        queryKey: ['inventory', 'blood-component-types-config'],
        queryFn: () => componentTypesConfigApi.list(),
        staleTime: 5 * 60_000,
    })

export const useUpdateBloodComponentType = () => {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (p: { id: string; body: UpdateBloodComponentTypeRequest }) =>
            componentTypesConfigApi.update(p.id, p.body),
        onSuccess: async () => {
            await Promise.all([
                qc.invalidateQueries({ queryKey: ['inventory'] }),
                qc.invalidateQueries({ queryKey: ['clinical', 'componentTypes'] }),
                qc.invalidateQueries({ queryKey: ['coordination', 'componentTypes'] }),
            ])
        },
    })
}

export const useRelocateBag = () => {
    const done = useInvalidate()
    return useMutation({
        mutationFn: (p: { bagId: string; body: RelocateRequest }) => stockApi.relocate(p.bagId, p.body),
        onSuccess: done,
    })
}

export const useTransitionBag = () => {
    const done = useInvalidate()
    return useMutation({ mutationFn: (b: TransitionRequest) => stockApi.transition(b), onSuccess: done })
}

export const useStockCountSessions = (params?: {
    locationId?: string
    status?: string
    pageNumber?: number
    pageSize?: number
}) =>
    useQuery({
        queryKey: ['inventory', 'stock-counts', params],
        queryFn: () => stockCountsApi.list(params),
        placeholderData: keepPreviousData,
    })

export const useStockCountDetail = (stockCountId: string | null) =>
    useQuery({
        queryKey: ['inventory', 'stock-counts', 'detail', stockCountId],
        queryFn: () => stockCountsApi.getById(stockCountId as string),
        enabled: Boolean(stockCountId),
    })

export const useCreateStockCount = () => {
    const done = useInvalidate()
    return useMutation({
        mutationFn: (body: CreateStockCountSessionRequest) => stockCountsApi.create(body),
        onSuccess: done,
    })
}

export const useScanStockCountBarcode = () => {
    const done = useInvalidate()
    return useMutation({
        mutationFn: (p: { stockCountId: string; body: ScanStockCountBarcodeRequest }) =>
            stockCountsApi.scan(p.stockCountId, p.body),
        onSuccess: done,
    })
}

export const useRemoveStockCountItem = () => {
    const done = useInvalidate()
    return useMutation({
        mutationFn: (p: { stockCountId: string; itemId: string }) =>
            stockCountsApi.removeItem(p.stockCountId, p.itemId),
        onSuccess: done,
    })
}

export const useCompleteStockCount = () => {
    const done = useInvalidate()
    return useMutation({
        mutationFn: (p: { stockCountId: string; body: CloseStockCountSessionRequest }) =>
            stockCountsApi.complete(p.stockCountId, p.body),
        onSuccess: done,
    })
}

export const useCancelStockCount = () => {
    const done = useInvalidate()
    return useMutation({
        mutationFn: (p: { stockCountId: string; body: CloseStockCountSessionRequest }) =>
            stockCountsApi.cancel(p.stockCountId, p.body),
        onSuccess: done,
    })
}

/** Gửi lại các lệnh trong hàng đợi ngoại tuyến (có kiểm tra TTL 2 giờ & khóa đa tab). */
export const useOfflineSync = () => {
    const items = useOfflineQueue()
    const done = useInvalidate()
    const [busyId, setBusyId] = useState<string | null>(null)
    const [syncing, setSyncing] = useState(false)

    /** true = gửi xong; false = giữ lại (mất mạng, hết hạn TTL, đang khóa ở tab khác, hoặc BE từ chối). */
    const syncOne = useCallback(
        async (item: OfflineTransition, skipLock = false) => {
            if (isOfflineExpired(item)) {
                markOfflineError(item.id, 'Lệnh đã quá thời hạn 2 giờ, không thể gửi lại. Vui lòng quét lại túi máu.')
                return false
            }

            if (!skipLock && !acquireOfflineSyncLock()) {
                return false
            }

            setBusyId(item.id)
            try {
                await stockApi.transition(toRequest(item))
                removeOffline(item.id)
                await done()
                return true
            } catch (e) {
                if (!isNetworkError(e)) markOfflineError(item.id, parseApiError(e).message)
                return false
            } finally {
                setBusyId(null)
                if (!skipLock) releaseOfflineSyncLock()
            }
        },
        // eslint-disable-next-line react-hooks/exhaustive-deps
        [],
    )

    const syncAll = useCallback(async () => {
        if (!acquireOfflineSyncLock()) {
            return { sent: 0, lockedByOtherTab: true }
        }

        setSyncing(true)
        let ok = 0
        try {
            for (const it of items) {
                if (isOfflineExpired(it)) {
                    markOfflineError(it.id, 'Lệnh đã quá thời hạn 2 giờ, vui lòng quét lại túi máu.')
                    continue
                }
                if (await syncOne(it, true)) ok++
                else if (!navigator.onLine) break
            }
            return { sent: ok, lockedByOtherTab: false }
        } finally {
            setSyncing(false)
            releaseOfflineSyncLock()
        }
    }, [items, syncOne])

    return { items, busyId, syncing, syncOne, syncAll }
}