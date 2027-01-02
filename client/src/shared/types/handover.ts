import type { AboGroup, RhValue } from './medical'

export type HandoverComponentCode = 'WB' | 'PRBC' | 'FFP' | 'PLT'
export type HandoverUrgencyLevel = 'ROUTINE' | 'URGENT' | 'EMERGENCY'
export type HandoverIssuanceMode = 'FULL_CROSSMATCH' | 'URGENT_PENDING_AHG' | 'EMERGENCY_BYPASS'
export type HandoverRequestStatus = 'DRAFT' | 'PENDING' | 'READY' | 'COMPLETED' | 'REJECTED'
export type HandoverSessionStatus = 'PREPARING' | 'DISPATCHED' | 'RECEIVED' | 'CANCELLED' | 'EXPIRED'
export type ReturnBatchStatus = 'PREPARING' | 'DISPATCHED' | 'RECEIVED_AT_BBNK' | 'COMPLETED' | 'CANCELLED'

export interface PendingHandoverSessionFilter {
    sessionCode?: string
    requestCode?: string
    doctorId?: string
    doctorName?: string
}

export interface CreateHandoverSessionRequest {
    barcodes: string[]
    requestId?: string
    timeoutMinutes?: number
}

export interface OpenHandoverBatchRequest {
    requestId: string
    barcodes?: string[]
    timeoutMinutes?: number
    notes?: string
}

export interface ScanBagForDispatchRequest {
    bagCode: string
}

export interface DispatchHandoverBatchRequest {
    allowPartialDispatch?: boolean
    partialDispatchReason?: string
    timeoutMinutes?: number
    notes?: string
}

export interface ConfirmReceiveHandoverBatchRequest {
    confirmedBagCount?: number
    expectedPatientCode?: string
}

export interface ConfirmHandoverSessionRequest {
    scannedBarcodes: string[]
    expectedPatientCode?: string
}

export interface CancelHandoverSessionRequest {
    cancelReason?: string
}

export interface HandoverSessionItemDto {
    allocationId: string
    bagId: string
    barcode: string
    componentTypeId: string
    componentCode: HandoverComponentCode | string
    componentName: string
    bloodType: string
    volumeMl: number
    expiredAt: string
    bagStatus: string
    locationName?: string | null
    isScannedAtDispatch: boolean
    scannedAt?: string | null
}

export interface HandoverSessionDto {
    handoverSessionId: string
    sessionCode: string
    batchCode: string
    status: HandoverSessionStatus
    createdAt: string
    dispatchedAt?: string | null
    expiresAt: string
    remainingSeconds: number
    confirmedAt?: string | null
    cancelledAt?: string | null
    notes?: string | null
    cancelReason?: string | null
    initiatedById: string
    initiatedByName?: string | null
    dispatchedById?: string | null
    dispatchedByName?: string | null
    confirmedById?: string | null
    confirmedByName?: string | null
    cancelledById?: string | null
    cancelledByName?: string | null
    requestId: string
    requestCode: string
    doctorId?: string | null
    doctorName?: string | null
    departmentName?: string | null
    isOwnRequest: boolean
    urgencyLevel: HandoverUrgencyLevel
    issuanceMode?: HandoverIssuanceMode
    issuanceModeText?: string
    patientCode: string
    patientName: string
    patientBloodType: string
    requestStatus: HandoverRequestStatus
    currentStep: number
    totalItemsCount: number
    scannedItemsCount: number
    totalVolumeMl?: number
    scannedVolumeMl?: number
    requestTotalRequestedVolumeMl?: number
    isExcessVolumeDispatchWarning?: boolean
    excessVolumeDispatchWarning?: string | null
    items: HandoverSessionItemDto[]
}

export type HandoverBloodGroup = {
    bloodType: AboGroup
    rhFactor: RhValue
}

export interface ReservedHandoverFilter {
    search?: string
    urgencyLevel?: string
}

export interface ReservedHandoverBagDto {
    allocationId: string
    bagId: string
    barcode: string
    componentTypeId: string
    componentCode: HandoverComponentCode | string
    componentName: string
    bloodType: string
    volumeMl: number
    expiredAt: string
    isExpired: boolean
    locationName?: string | null
    reservedAt: string
    reservationExpiresAt?: string | null
    reservedByName?: string | null
    activeSessionId?: string | null
    activeSessionCode?: string | null
    crossmatchStatus?: 'PENDING' | 'COMPATIBLE' | 'PARTIAL_22C_COMPATIBLE' | 'INCOMPATIBLE' | null
    crossmatchStatusText?: string
    canDispatchByCrossmatch?: boolean
    crossmatchBlockReason?: string | null
}

export interface ReservedHandoverRequestDto {
    requestId: string
    requestCode: string
    requestStatus: HandoverRequestStatus
    urgencyLevel: HandoverUrgencyLevel
    issuanceMode?: HandoverIssuanceMode
    issuanceModeText?: string
    patientCode: string
    patientName: string
    patientBloodType: string
    departmentName?: string | null
    doctorName?: string | null
    createdAt: string
    totalReservedBags: number
    totalReservedVolumeMl?: number
    totalRequestedVolumeMl?: number
    readyForSessionCount: number
    inPendingSessionCount: number
    bags: ReservedHandoverBagDto[]
}

export interface ReturnBatchChecklistDto {
    isUnusedFullVolume: boolean
    isBagIntact: boolean
    isLabelClear: boolean
    isStoredUnder30Mins: boolean
}

export interface CreateReturnBatchItemRequest {
    bagCode: string
    returnReason: string
    checklist?: ReturnBatchChecklistDto
}

export interface CreateAndDispatchReturnBatchRequest {
    departmentId?: string
    notes?: string
    items: CreateReturnBatchItemRequest[]
}

export interface ReceiveReturnBatchRequest {
    notes?: string
}

export interface ReturnBatchFilter {
    search?: string
    status?: ReturnBatchStatus | string
    pageNumber?: number
    pageSize?: number
}

export interface ReturnBatchItemDto {
    returnId: string
    returnCode: string
    allocationId: string
    bagId: string
    barcode: string
    componentCode: HandoverComponentCode | string
    componentName: string
    bloodType: string
    volumeMl: number
    expiredAt: string
    isExpired: boolean
    requestId: string
    requestCode: string
    patientCode: string
    patientName: string
    returnReason: string
    qualified: boolean
    finalAction: 'PENDING_INSPECTION' | 'RESTOCK' | 'DISCARD' | 'CANCELLED'
    bagStatus: string
    processedAt: string
    allowRestock: boolean
    previousRestockCount: number
    maxRestockCount: number
    maxOutsideMinutesForRestock?: number | null
    minTemp: number
    maxTemp: number
    storageTemperatureLabel: string
    requiresMandatoryDiscard: boolean
    mandatoryDiscardReasons: string[]
    clinicalChecklistWarnings: string[]
}

export interface ReturnBatchDto {
    batchId: string
    batchCode: string
    status: ReturnBatchStatus
    departmentId: string
    departmentName: string
    createdByUserId?: string | null
    createdByName?: string | null
    createdAt: string
    dispatchedByUserId?: string | null
    dispatchedByName?: string | null
    dispatchedAt?: string | null
    receivedByUserId?: string | null
    receivedByName?: string | null
    receivedAt?: string | null
    completedAt?: string | null
    notes?: string | null
    totalItems: number
    totalVolumeMl?: number
    pendingInspectionCount: number
    restockedCount: number
    discardedCount: number
    cancelledCount: number
    items: ReturnBatchItemDto[]
}
