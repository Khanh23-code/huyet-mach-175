import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { message } from 'antd'
import { PERMISSIONS } from '@/config/permissions'
import { usePermission } from '@/features/auth/usePermission'
import { clinicalApi } from './clinicalApi'
import { parseApiError } from '@/services/apiError'
import type {
    CancelBloodReturnRequest,
    ClinicalBloodRequestFilter,
    ConfirmHandoverSessionRequest,
    ConfirmReceiveHandoverBatchRequest,
    ConfirmTransfusionRequest,
    CreateAndDispatchReturnBatchRequest,
    CreateBloodRequestDto,
    CreateBloodReturnRequest,
    CreatePatientRequest,
    HandoverSessionDto,
    PatientFilterDto,
    PendingBloodReturnFilter,
    PendingHandoverSessionFilter,
    ReturnBatchFilter,
    UpdateBloodRequestDto,
} from './types'

const SESSION_CACHE_OPTIONS = {
    staleTime: Infinity,
    gcTime: Infinity,
    refetchOnMount: false,
    refetchOnWindowFocus: false,
    refetchOnReconnect: false,
} as const

export const CLINICAL_QUERY_KEYS = {
    patients: (filter?: PatientFilterDto) => ['clinical', 'patients', filter] as const,
    requests: (filter?: ClinicalBloodRequestFilter) => ['clinical', 'requests', filter] as const,
    detail: (id: string) => ['clinical', 'request', id] as const,
    pendingHandoverSessions: (filter?: PendingHandoverSessionFilter) =>
        ['clinical', 'handoverSessions', 'pending', filter] as const,
    handoverSessionDetail: (sessionId: string) =>
        ['clinical', 'handoverSessions', sessionId] as const,
    handoverBatchDetail: (batchCode: string) =>
        ['clinical', 'handoverBatches', batchCode] as const,
    transfusionScan: (barcode: string) => ['clinical', 'transfusionScan', barcode] as const,
    pendingReturns: (filter?: PendingBloodReturnFilter) => ['clinical', 'pendingReturns', filter] as const,
    returnBatches: (filter?: ReturnBatchFilter) => ['clinical', 'returnBatches', filter] as const,
    returnBatchDetail: (batchCode: string) => ['clinical', 'returnBatch', batchCode] as const,
    eligibleReturnBags: () => ['clinical', 'eligibleReturnBags'] as const,
    componentTypes: () => ['clinical', 'componentTypes'] as const,
}

/** Hook tra cứu danh sách hồ sơ bệnh nhân từ CSDL */
export function usePatients(filter: PatientFilterDto, options?: { enabled?: boolean }) {
    const { can } = usePermission()
    const canView = can(PERMISSIONS.BLOOD_REQUEST_VIEW)

    return useQuery({
        queryKey: CLINICAL_QUERY_KEYS.patients(filter),
        queryFn: () => clinicalApi.getPatients(filter),
        placeholderData: keepPreviousData,
        enabled: canView && (options?.enabled ?? true),
    })
}

/** Hook tạo mới hồ sơ bệnh nhân */
export function useCreatePatient() {
    const queryClient = useQueryClient()

    return useMutation({
        mutationFn: (dto: CreatePatientRequest) => clinicalApi.createPatient(dto),
        onSuccess: (data) => {
            queryClient.invalidateQueries({ queryKey: ['clinical', 'patients'] })
            message.success(`Đã tạo hồ sơ bệnh nhân ${data.fullName} (${data.patientCode})`)
        },
        onError: (err: unknown) => {
            message.error(parseApiError(err).message)
        },
    })
}

/** Hook lấy danh sách phiếu yêu cầu máu phía Lâm sàng */
export function useClinicalRequests(
    filter: ClinicalBloodRequestFilter,
    options?: { enabled?: boolean },
) {
    const { can } = usePermission()
    const canView = can(PERMISSIONS.BLOOD_REQUEST_VIEW)

    return useQuery({
        queryKey: CLINICAL_QUERY_KEYS.requests(filter),
        queryFn: () => clinicalApi.getRequests(filter),
        placeholderData: keepPreviousData,
        enabled: canView && (options?.enabled ?? true),
        ...SESSION_CACHE_OPTIONS,
    })
}

/** Hook lấy chi tiết 1 phiếu yêu cầu */
export function useClinicalRequestDetail(id: string | null) {
    const { can } = usePermission()
    const canView = can(PERMISSIONS.BLOOD_REQUEST_VIEW)
    const validId = id?.trim() || ''

    return useQuery({
        queryKey: CLINICAL_QUERY_KEYS.detail(validId),
        queryFn: () => clinicalApi.getRequestById(validId),
        enabled: canView && validId.length > 0,
        ...SESSION_CACHE_OPTIONS,
    })
}

/** Hook tạo mới hoặc lưu nháp phiếu yêu cầu máu */
export function useCreateBloodRequest() {
    const queryClient = useQueryClient()

    return useMutation({
        mutationFn: (dto: CreateBloodRequestDto) => clinicalApi.createRequest(dto),
        onSuccess: (data, variables) => {
            queryClient.invalidateQueries({ queryKey: ['clinical', 'requests'] })
            queryClient.invalidateQueries({ queryKey: ['coordination'] })
            if (variables.isDraft) {
                message.success(`Đã lưu nháp phiếu yêu cầu thành công (${data.requestCode})`)
            } else {
                message.success(`Đã gửi phiếu yêu cầu ${data.requestCode} đến Ngân hàng máu!`)
            }
        },
        onError: (err: any) => {
            const msg = err?.response?.data?.message || err?.message || 'Có lỗi xảy ra khi tạo phiếu yêu cầu.'
            message.error(msg)
        },
    })
}

/** Hook cập nhật nội dung phiếu nháp (DRAFT) theo ID gốc */
export function useUpdateDraftRequest() {
    const queryClient = useQueryClient()

    return useMutation({
        mutationFn: ({ id, dto }: { id: string; dto: UpdateBloodRequestDto }) =>
            clinicalApi.updateDraftRequest(id, dto),
        onSuccess: (data) => {
            queryClient.invalidateQueries({ queryKey: ['clinical', 'requests'] })
            queryClient.invalidateQueries({ queryKey: CLINICAL_QUERY_KEYS.detail(data.requestId) })
            queryClient.invalidateQueries({ queryKey: ['coordination'] })
        },
        onError: (err: any) => {
            const msg = err?.response?.data?.message || err?.message || 'Có lỗi xảy ra khi cập nhật phiếu nháp.'
            message.error(msg)
        },
    })
}

/** Hook gửi chính thức phiếu nháp (DRAFT -> PENDING) theo ID gốc */
export function useSubmitDraftRequest() {
    const queryClient = useQueryClient()

    return useMutation({
        mutationFn: (id: string) => clinicalApi.submitDraftRequest(id),
        onSuccess: (data) => {
            queryClient.invalidateQueries({ queryKey: ['clinical', 'requests'] })
            queryClient.invalidateQueries({ queryKey: CLINICAL_QUERY_KEYS.detail(data.requestId) })
            queryClient.invalidateQueries({ queryKey: ['coordination'] })
            message.success(`Đã gửi phiếu yêu cầu ${data.requestCode} đến Ngân hàng máu!`)
        },
        onError: (err: any) => {
            const msg = err?.response?.data?.message || err?.message || 'Có lỗi xảy ra khi gửi phiếu yêu cầu.'
            message.error(msg)
        },
    })
}

/** Hook bác sĩ hủy phiếu yêu cầu máu đang ở trạng thái DRAFT hoặc PENDING */
export function useCancelBloodRequest() {
    const queryClient = useQueryClient()

    return useMutation({
        mutationFn: ({ id, cancelReason }: { id: string; cancelReason?: string }) =>
            clinicalApi.cancelRequest(id, cancelReason),
        onSuccess: (data) => {
            queryClient.invalidateQueries({ queryKey: ['clinical', 'requests'] })
            queryClient.invalidateQueries({ queryKey: CLINICAL_QUERY_KEYS.detail(data.requestId) })
            queryClient.invalidateQueries({ queryKey: ['coordination'] })
            message.success(`Đã hủy phiếu yêu cầu ${data.requestCode}.`)
        },
        onError: (err: unknown) => {
            message.error(parseApiError(err).message)
        },
    })
}

/** Hook lấy danh sách phiên bàn giao máu đang chờ xác nhận tại Lâm sàng */
export function usePendingHandoverSessions(
    filter?: PendingHandoverSessionFilter,
    options?: { enabled?: boolean; refetchInterval?: number | false },
) {
    const { can } = usePermission()
    const canView = can(PERMISSIONS.BLOOD_REQUEST_VIEW)

    return useQuery({
        queryKey: CLINICAL_QUERY_KEYS.pendingHandoverSessions(filter),
        queryFn: () => clinicalApi.getPendingHandoverSessions(filter),
        enabled: canView && (options?.enabled ?? true),
        refetchInterval: options?.refetchInterval ?? false,
        ...SESSION_CACHE_OPTIONS,
    })
}

/** Hook xem chi tiết một phiên bàn giao máu */
export function useHandoverSessionDetail(
    sessionId: string | null,
    options?: {
        enabled?: boolean
        refetchInterval?: number | false | ((data?: HandoverSessionDto) => number | false)
    },
) {
    const { can } = usePermission()
    const canView = can(PERMISSIONS.BLOOD_REQUEST_VIEW)
    const validId = sessionId?.trim() || ''
    const intervalOption = options?.refetchInterval

    return useQuery({
        queryKey: CLINICAL_QUERY_KEYS.handoverSessionDetail(validId),
        queryFn: () => clinicalApi.getHandoverSessionById(validId),
        enabled: canView && validId.length > 0 && (options?.enabled ?? true),
        refetchInterval:
            typeof intervalOption === 'function'
                ? (query) => intervalOption(query.state.data)
                : (intervalOption ?? false),
        ...SESSION_CACHE_OPTIONS,
    })
}

/** Hook xem chi tiết lô bàn giao theo mã barcode lô (CLIN) */
export function useHandoverBatchByCode(
    batchCode: string | null,
    options?: {
        enabled?: boolean
        refetchInterval?: number | false | ((data?: HandoverSessionDto) => number | false)
    },
) {
    const { can } = usePermission()
    const canView = can(PERMISSIONS.BLOOD_REQUEST_VIEW)
    const validCode = batchCode?.trim() || ''
    const intervalOption = options?.refetchInterval

    return useQuery({
        queryKey: CLINICAL_QUERY_KEYS.handoverBatchDetail(validCode),
        queryFn: () => clinicalApi.getHandoverBatchByCode(validCode),
        enabled: canView && validCode.length > 0 && (options?.enabled ?? true),
        refetchInterval:
            typeof intervalOption === 'function'
                ? (query) => intervalOption(query.state.data)
                : (intervalOption ?? false),
        ...SESSION_CACHE_OPTIONS,
    })
}

/** Hook quét đối soát & xác nhận nhận lô túi máu theo phiên (Pha 2 - CLIN) */
export function useConfirmHandoverSession() {
    const queryClient = useQueryClient()

    return useMutation({
        mutationFn: ({ sessionId, data }: { sessionId: string; data: ConfirmHandoverSessionRequest }) =>
            clinicalApi.confirmHandoverSession(sessionId, data),
        onSuccess: (data) => {
            queryClient.invalidateQueries({ queryKey: ['clinical'] })
            queryClient.invalidateQueries({ queryKey: ['coordination'] })
            queryClient.invalidateQueries({ queryKey: ['inventory'] })
            message.success(`Đã xác nhận nhận lô ${data.items.length} túi máu thuộc phiên ${data.sessionCode}!`)
        },
        onError: (err: unknown) => {
            message.error(parseApiError(err).message)
        },
    })
}

/** Hook xác nhận nhận cả lô bàn giao bằng 1 lần quét batchCode (Bước 3 - CLIN) */
export function useConfirmReceiveHandoverBatch() {
    const queryClient = useQueryClient()

    return useMutation({
        mutationFn: ({ batchCode, data }: { batchCode: string; data?: ConfirmReceiveHandoverBatchRequest }) =>
            clinicalApi.confirmReceiveHandoverBatch(batchCode, data),
        onSuccess: (data) => {
            queryClient.invalidateQueries({ queryKey: ['clinical'] })
            queryClient.invalidateQueries({ queryKey: ['coordination'] })
            queryClient.invalidateQueries({ queryKey: ['inventory'] })
            message.success(`Đã xác nhận nhận đủ lô ${data.batchCode || data.sessionCode} (${data.items.length} túi máu)!`)
        },
        onError: (err: unknown) => {
            message.error(parseApiError(err).message)
        },
    })
}

/** Hook xác nhận bắt đầu truyền máu thực tế tại giường (ISSUED -> TRANSFUSED) */
export function useConfirmTransfusion() {
    const queryClient = useQueryClient()

    return useMutation({
        mutationFn: (payload: ConfirmTransfusionRequest) => clinicalApi.confirmTransfusion(payload),
        onSuccess: (data) => {
            queryClient.invalidateQueries({ queryKey: ['clinical'] })
            queryClient.invalidateQueries({ queryKey: ['coordination'] })
            queryClient.invalidateQueries({ queryKey: ['inventory'] })
            message.success(`Đã xác nhận bắt đầu truyền túi máu ${data.barcode} cho NB ${data.patientName}.`)
        },
        onError: (err: unknown) => {
            message.error(parseApiError(err).message)
        },
    })
}

/** Hook lập phiếu hoàn trả túi máu */
export function useCreateReturn() {
    const queryClient = useQueryClient()

    return useMutation({
        mutationFn: (payload: CreateBloodReturnRequest) => clinicalApi.createReturn(payload),
        onSuccess: (data) => {
            queryClient.invalidateQueries({ queryKey: ['clinical'] })
            queryClient.invalidateQueries({ queryKey: ['coordination'] })
            queryClient.invalidateQueries({ queryKey: ['inventory'] })
            if (data.isEligibleForRestockEvaluation) {
                message.success(`Đã lập phiếu hoàn trả thành công túi máu ${data.barcode} (Mã phiếu ${data.returnCode})`)
            } else {
                message.warning(
                    `Đã lập phiếu hoàn trả ${data.returnCode} cho túi ${data.barcode} kèm cảnh báo không đạt tái nhập kho (${data.warningFlags.join('; ')}).`,
                )
            }
        },
        onError: (err: unknown) => {
            message.error(parseApiError(err).message)
        },
    })
}

/** Hook đóng gói và xuất lô hoàn trả túi máu từ Lâm sàng (Bước 1 - CLIN) */
export function useCreateAndDispatchReturnBatch() {
    const queryClient = useQueryClient()

    return useMutation({
        mutationFn: (payload: CreateAndDispatchReturnBatchRequest) =>
            clinicalApi.createAndDispatchReturnBatch(payload),
        onSuccess: (data) => {
            queryClient.invalidateQueries({ queryKey: ['clinical'] })
            queryClient.invalidateQueries({ queryKey: ['coordination'] })
            queryClient.invalidateQueries({ queryKey: ['inventory'] })
            message.success(`Đã chốt lô hoàn trả ${data.batchCode} (${data.totalItems} túi máu)!`)
        },
        onError: (err: unknown) => {
            message.error(parseApiError(err).message)
        },
    })
}

/** Hook hủy phiếu hoàn trả lập nhầm (chưa kiểm định) */
export function useCancelReturn() {
    const queryClient = useQueryClient()

    return useMutation({
        mutationFn: ({ returnId, data }: { returnId: string; data?: CancelBloodReturnRequest }) =>
            clinicalApi.cancelReturn(returnId, data),
        onSuccess: (data) => {
            queryClient.invalidateQueries({ queryKey: ['clinical'] })
            queryClient.invalidateQueries({ queryKey: ['coordination'] })
            queryClient.invalidateQueries({ queryKey: ['inventory'] })
            message.success(`Đã hủy phiếu hoàn trả ${data.returnCode}; túi ${data.barcode} được khôi phục về trạng thái đã xuất kho.`)
        },
        onError: (err: unknown) => {
            message.error(parseApiError(err).message)
        },
    })
}

/** Hook lấy danh sách loại chế phẩm máu */
export function useComponentTypes() {
    return useQuery({
        queryKey: CLINICAL_QUERY_KEYS.componentTypes(),
        queryFn: () => clinicalApi.getComponentTypes(),
        ...SESSION_CACHE_OPTIONS,
    })
}

/** Hook lấy danh sách phiếu hoàn trả đang chờ kiểm định tại khoa */
export function usePendingBloodReturns(
    filter?: PendingBloodReturnFilter,
    options?: { enabled?: boolean },
) {
    const { can } = usePermission()
    const canView = can(PERMISSIONS.BLOOD_RETURN_VIEW)

    return useQuery({
        queryKey: CLINICAL_QUERY_KEYS.pendingReturns(filter),
        queryFn: () => clinicalApi.getPendingReturns(filter),
        enabled: canView && (options?.enabled ?? true),
        ...SESSION_CACHE_OPTIONS,
    })
}

/** Hook lấy danh sách lô hoàn trả máu */
export function useReturnBatches(
    filter?: ReturnBatchFilter,
    options?: { enabled?: boolean },
) {
    const { can } = usePermission()
    const canView = can(PERMISSIONS.BLOOD_RETURN_VIEW)

    return useQuery({
        queryKey: CLINICAL_QUERY_KEYS.returnBatches(filter),
        queryFn: () => clinicalApi.getReturnBatches(filter),
        enabled: canView && (options?.enabled ?? true),
        ...SESSION_CACHE_OPTIONS,
    })
}

/** Hook xem chi tiết lô hoàn trả theo mã barcode lô */
export function useReturnBatchByCode(
    batchCode: string | null,
    options?: { enabled?: boolean },
) {
    const { can } = usePermission()
    const canView = can(PERMISSIONS.BLOOD_RETURN_VIEW)
    const validCode = batchCode?.trim() || ''

    return useQuery({
        queryKey: CLINICAL_QUERY_KEYS.returnBatchDetail(validCode),
        queryFn: () => clinicalApi.getReturnBatchByCode(validCode),
        enabled: canView && validCode.length > 0 && (options?.enabled ?? true),
        ...SESSION_CACHE_OPTIONS,
    })
}

/**
 * Lấy danh sách túi máu đủ điều kiện hoàn trả (và túi không đủ điều kiện để khóa chọn)
 * qua 1 API tổng hợp duy nhất từ Backend: GET /api/blood-returns/eligible-bags.
 */
export function useEligibleReturnBags(options?: { enabled?: boolean }) {
    const { can } = usePermission()
    const canViewReturns = can(PERMISSIONS.BLOOD_RETURN_VIEW)

    return useQuery({
        queryKey: CLINICAL_QUERY_KEYS.eligibleReturnBags(),
        enabled: canViewReturns && (options?.enabled ?? true),
        queryFn: () => clinicalApi.getEligibleReturnBags(),
        ...SESSION_CACHE_OPTIONS,
    })
}
