import { axiosClient } from '@/services/axiosClient'
import type { PagedResult } from '@/shared/types/api'
import type {
    AllocateBloodBagsRequest,
    AllocateBloodBagsResponse,
    AvailableBloodBagDto,
    BloodCoordinationQueueFilter,
    BloodRequestDetailDto,
    CancelHandoverSessionRequest,
    ComponentTypeOption,
    CoordinationQueueItemDto,
    CreateHandoverSessionRequest,
    DispatchHandoverBatchRequest,
    HandoverSessionDto,
    IssuedHandoverBagDto,
    IssuedHandoverBagFilterDto,
    OpenHandoverBatchRequest,
    PendingHandoverSessionFilter,
    RejectBloodRequestDto,
    RejectBloodRequestResponse,
    ReservedHandoverFilter,
    ReservedHandoverRequestDto,
    ScanBagForDispatchRequest,
    SupplyDemandResponse,
} from './types'

const COMPONENT_TAB_ORDER = ['PRBC', 'PLT', 'FFP', 'WB']

export const coordinationApi = {
    /**
     * Thống kê Bảng điều phối Cung - Cầu theo loại chế phẩm
     * GET /api/blood-coordination/supply-demand?componentTypeId={id}
     */
    getSupplyDemand: (componentTypeId: string) =>
        axiosClient
            .get<SupplyDemandResponse>('/api/blood-coordination/supply-demand', {
                params: { componentTypeId },
            })
            .then((res) => res.data),

    /**
     * Lấy danh sách loại chế phẩm máu phục vụ chuyển tab
     */
    getComponentTypes: async (): Promise<ComponentTypeOption[]> => {
        const res = await axiosClient.get<ComponentTypeOption[]>('/api/inventory/blood-component-types')
        const items = Array.isArray(res.data) ? [...res.data] : []
        return items.sort((a, b) => {
            const ia = COMPONENT_TAB_ORDER.indexOf(a.typeCode.toUpperCase())
            const ib = COMPONENT_TAB_ORDER.indexOf(b.typeCode.toUpperCase())
            return (ia === -1 ? 99 : ia) - (ib === -1 ? 99 : ib)
        })
    },

    /**
     * Lấy danh sách hàng đợi yêu cầu máu chờ xử lý
     * GET /api/blood-coordination/queue
     */
    getQueue: (params?: BloodCoordinationQueueFilter) =>
        axiosClient
            .get<PagedResult<CoordinationQueueItemDto>>('/api/blood-coordination/queue', { params })
            .then((res) => res.data),

    /**
     * Xem thông tin chi tiết một phiếu yêu cầu máu
     * GET /api/blood-requests/{id}
     */
    getRequestDetail: (id: string) =>
        axiosClient
            .get<BloodRequestDetailDto>(`/api/blood-requests/${id}`)
            .then((res) => res.data),

    /**
     * Từ chối phiếu yêu cầu máu kèm lý do
     * PUT /api/blood-requests/{id}/reject
     */
    rejectRequest: (id: string, data: RejectBloodRequestDto) =>
        axiosClient
            .put<RejectBloodRequestResponse>(`/api/blood-requests/${id}/reject`, data)
            .then((res) => res.data),

    /**
     * Lấy danh sách túi máu khả dụng để giữ chỗ cho dòng y lệnh
     * GET /api/blood-coordination/requests/{requestId}/items/{requestItemId}/available-bags
     */
    getAvailableBags: (
        requestId: string,
        requestItemId: string,
        includeCompatible = false,
        allowEmergencyRhOverride = false,
    ) =>
        axiosClient
            .get<AvailableBloodBagDto[]>(
                `/api/blood-coordination/requests/${requestId}/items/${requestItemId}/available-bags`,
                { params: { includeCompatible, allowEmergencyRhOverride } },
            )
            .then((res) => res.data),

    /**
     * Xác nhận giữ chỗ các túi máu đã chọn cho dòng y lệnh
     * POST /api/blood-coordination/requests/{requestId}/items/{requestItemId}/allocate
     */
    allocateBags: (requestId: string, requestItemId: string, data: AllocateBloodBagsRequest) =>
        axiosClient
            .post<AllocateBloodBagsResponse>(
                `/api/blood-coordination/requests/${requestId}/items/${requestItemId}/allocate`,
                data,
            )
            .then((res) => res.data),

    /**
     * Lấy danh sách đơn yêu cầu kèm các túi máu đang giữ chỗ (RESERVED)
     * GET /api/blood-handovers/reserved-requests
     */
    getReservedRequests: (params?: ReservedHandoverFilter) =>
        axiosClient
            .get<ReservedHandoverRequestDto[]>('/api/blood-handovers/reserved-requests', { params })
            .then((res) => res.data),

    /**
     * Khởi tạo phiên bàn giao máu 2 pha theo lô (Pha 1 - BBNK)
     * POST /api/blood-handovers/sessions
     */
    createHandoverSession: (data: CreateHandoverSessionRequest) =>
        axiosClient
            .post<HandoverSessionDto>('/api/blood-handovers/sessions', data)
            .then((res) => res.data),

    /**
     * Lấy danh sách phiên bàn giao đang chờ xác nhận tại quầy
     * GET /api/blood-handovers/sessions/pending
     */
    getPendingHandoverSessions: (params?: PendingHandoverSessionFilter) =>
        axiosClient
            .get<HandoverSessionDto[]>('/api/blood-handovers/sessions/pending', { params })
            .then((res) => res.data),

    /**
     * Xem chi tiết một phiên bàn giao máu
     * GET /api/blood-handovers/sessions/{sessionId}
     */
    getHandoverSessionById: (sessionId: string) =>
        axiosClient
            .get<HandoverSessionDto>(`/api/blood-handovers/sessions/${sessionId}`)
            .then((res) => res.data),

    /**
     * Hủy sớm phiên bàn giao tại quầy (BBNK)
     * POST /api/blood-handovers/sessions/{sessionId}/cancel
     */
    cancelHandoverSession: (sessionId: string, data?: CancelHandoverSessionRequest) =>
        axiosClient
            .post<HandoverSessionDto>(`/api/blood-handovers/sessions/${sessionId}/cancel`, data ?? {})
            .then((res) => res.data),

    /**
     * Mở lô bàn giao mới (PREPARING) cho một phiếu yêu cầu (Bước 1 - BBNK)
     * POST /api/blood-handovers/batches/open
     */
    openHandoverBatch: (data: OpenHandoverBatchRequest) =>
        axiosClient
            .post<HandoverSessionDto>('/api/blood-handovers/batches/open', data)
            .then((res) => res.data),

    /**
     * Quét từng túi máu vào lô khi xuất kho (Bước 1 - BBNK)
     * POST /api/blood-handovers/sessions/{sessionId}/scan-dispatch
     */
    scanBagForDispatch: (sessionId: string, data: ScanBagForDispatchRequest) =>
        axiosClient
            .post<HandoverSessionDto>(`/api/blood-handovers/sessions/${sessionId}/scan-dispatch`, data)
            .then((res) => res.data),

    /**
     * Chốt xuất kho & sinh mã lô bàn giao (Bước 2 - BBNK)
     * POST /api/blood-handovers/sessions/{sessionId}/dispatch
     */
    dispatchHandoverBatch: (sessionId: string, data?: DispatchHandoverBatchRequest) =>
        axiosClient
            .post<HandoverSessionDto>(`/api/blood-handovers/sessions/${sessionId}/dispatch`, data ?? {})
            .then((res) => res.data),

    /**
     * Tra cứu lô bàn giao theo mã barcode lô
     * GET /api/blood-handovers/batches/{batchCode}
     */
    getHandoverBatchByCode: (batchCode: string) =>
        axiosClient
            .get<HandoverSessionDto>(`/api/blood-handovers/batches/${encodeURIComponent(batchCode.trim())}`)
            .then((res) => res.data),

    /**
     * Lấy danh sách túi máu đã xuất kho bàn giao (ISSUED / TRANSFUSED) kèm thông tin phiếu lĩnh & người bàn giao
     * GET /api/blood-handovers/issued-bags
     */
    getIssuedHandoverBags: (params?: IssuedHandoverBagFilterDto) =>
        axiosClient
            .get<PagedResult<IssuedHandoverBagDto>>('/api/blood-handovers/issued-bags', { params })
            .then((res) => res.data),
}
