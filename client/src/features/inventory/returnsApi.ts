import { axiosClient } from '@/services/axiosClient'
import type { PagedResult } from '@/shared/types/api'
import type {
    PendingBloodReturnDto,
    PendingBloodReturnFilter,
    ProcessBloodReturnRequest,
    ProcessBloodReturnResponse,
    ReceiveReturnBatchRequest,
    ReturnBatchDto,
    ReturnBatchFilter,
    ReturnInspectionDto,
} from './returnsTypes'

export const returnsApi = {
    pending: (params?: PendingBloodReturnFilter) =>
        axiosClient
            .get<PagedResult<PendingBloodReturnDto>>('/api/blood-returns/pending', { params })
            .then((r) => r.data),

    scan: (barcode: string) =>
        axiosClient
            .get<ReturnInspectionDto>(`/api/blood-returns/scan/${encodeURIComponent(barcode.trim())}`)
            .then((r) => r.data),

    process: (returnId: string, body: ProcessBloodReturnRequest) =>
        axiosClient
            .put<ProcessBloodReturnResponse>(`/api/blood-returns/${returnId}/process`, body)
            .then((r) => r.data),

    getBatches: (params?: ReturnBatchFilter) =>
        axiosClient
            .get<PagedResult<ReturnBatchDto>>('/api/blood-returns/batches', { params })
            .then((r) => r.data),

    getBatchByCode: (batchCode: string) =>
        axiosClient
            .get<ReturnBatchDto>(`/api/blood-returns/batches/${encodeURIComponent(batchCode.trim())}`)
            .then((r) => r.data),

    receiveBatch: (batchCode: string, body?: ReceiveReturnBatchRequest) =>
        axiosClient
            .post<ReturnBatchDto>(
                `/api/blood-returns/batches/${encodeURIComponent(batchCode.trim())}/receive`,
                body ?? {},
            )
            .then((r) => r.data),
}
