export type {
    CancelHandoverSessionRequest,
    CreateHandoverSessionRequest,
    DispatchHandoverBatchRequest,
    HandoverSessionDto,
    HandoverSessionItemDto,
    HandoverSessionStatus,
    OpenHandoverBatchRequest,
    PendingHandoverSessionFilter,
    ReservedHandoverBagDto,
    ReservedHandoverFilter,
    ReservedHandoverRequestDto,
    ScanBagForDispatchRequest,
} from '@/shared/types/handover'

export type ComponentCode = 'PRBC' | 'PLT' | 'FFP' | 'WB'
export type UrgencyLevel = 'ROUTINE' | 'URGENT' | 'EMERGENCY'
export type IssuanceMode = 'FULL_CROSSMATCH' | 'URGENT_PENDING_AHG' | 'EMERGENCY_BYPASS'
export type RequestStatus = 'DRAFT' | 'PENDING' | 'READY' | 'COMPLETED' | 'REJECTED'

export interface ComponentTypeOption {
    componentTypeId: string
    typeCode: string
    typeName: string
    lifeDays?: number
    storageTemperature?: string
}

export interface SupplyDemandDetailDto {
    bloodType: string // "O+", "O-", "A+", "A-", "B+", "B-", "AB+", "AB-"
    stockUnits: number
    demandUnits: number
    stockVolumeMl: number
    demandVolumeMl: number
    isShortage: boolean
    shortageUnits: number
    shortageVolumeMl: number
}

export interface SupplyDemandResponse {
    componentTypeId: string
    componentCode: ComponentCode | string
    componentName: string
    totalAvailableStock: number
    totalPendingDemand: number
    totalAvailableVolumeMl: number
    totalPendingDemandVolumeMl: number
    criticalShortages: string[]
    details: SupplyDemandDetailDto[]
}

export type CoordinationQueueSortBy = 'newest' | 'oldest' | 'urgency'

export interface BloodCoordinationQueueFilter {
    search?: string
    urgencyLevel?: string
    sortBy?: CoordinationQueueSortBy
    pageNumber?: number
    pageSize?: number
}

export interface BloodRequestItemDetailDto {
    requestItemId: string
    componentTypeId: string
    componentCode: ComponentCode | string
    componentName: string
    requestedUnits: number
    allocatedUnits: number
    requestedVolumeMl: number
    allocatedVolumeMl: number
    remainingVolumeMl: number
    isFulfilledWithinTolerance: boolean
    isFulfilled: boolean
}

export interface CoordinationQueueItemDto {
    requestId: string
    requestCode: string
    departmentName?: string | null
    doctorName?: string | null
    patientId?: string | null
    patientCode: string
    patientName: string
    patientGender?: string | null
    patientDateOfBirth?: string | null
    patientBloodType?: string | null
    patientRh?: string | null
    hasRecentTransfusionOrPregnancy?: boolean
    issuanceMode?: IssuanceMode
    issuanceModeText?: string
    physicianEmergencyApproval?: string | null
    urgencyLevel: UrgencyLevel
    status: RequestStatus
    totalRequestedUnits: number
    totalAllocatedUnits: number
    totalRequestedVolumeMl: number
    totalAllocatedVolumeMl: number
    createdAt: string
    items: BloodRequestItemDetailDto[]
}

export interface BloodRequestAllocationDto {
    allocationId: string
    bagId: string
    barcode: string
    componentTypeId: string
    componentCode?: ComponentCode | string
    componentName: string
    bloodType?: string
    rhFactor?: string
    volumeMl: number
    expiredAt?: string
    bagStatus?: string
    status: string
    reservedAt?: string
    reservationExpiresAt?: string | null
    reservedByName?: string
    issuedAt?: string
    issuedByName?: string
    receivedByName?: string
}

export interface BloodRequestDetailDto {
    requestId: string
    requestCode: string
    doctorId?: string | null
    doctorName?: string | null
    departmentId?: string | null
    departmentName?: string | null
    patientId?: string | null
    patientCode: string
    patientName: string
    patientGender?: string | null
    patientDateOfBirth?: string | null
    patientBloodType?: string | null
    patientRh?: string | null
    hasRecentTransfusionOrPregnancy?: boolean
    issuanceMode?: IssuanceMode
    issuanceModeText?: string
    physicianEmergencyApproval?: string | null
    urgencyLevel: UrgencyLevel
    diagnosis?: string | null
    status: RequestStatus
    currentStep: number
    rejectionReason?: string | null
    totalRequestedUnits: number
    totalAllocatedUnits: number
    totalRequestedVolumeMl: number
    totalAllocatedVolumeMl: number
    createdAt: string
    items: BloodRequestItemDetailDto[]
    allocations: BloodRequestAllocationDto[]
}

export interface RejectBloodRequestDto {
    rejectionReason: string
}

export interface RejectBloodRequestResponse {
    requestId: string
    requestCode: string
    status: RequestStatus
    currentStep: number
    rejectionReason: string
    releasedBagCount: number
    rejectedAt: string
}

export type CompatibilityTier =
    | 'EXACT_MATCH'
    | 'MAJOR_COMPATIBLE'
    | 'MINOR_COMPATIBLE_WARNING'
    | 'EMERGENCY_RH_OVERRIDE'
    | 'INCOMPATIBLE'

export interface AvailableBloodBagDto {
    bagId: string
    barcode: string
    volumeMl: number
    expiresAt: string
    locationName?: string | null
    bloodType: string
    bloodTypeCode: string
    rhFactor: string
    isExactMatch: boolean
    isCompatible: boolean
    compatibilityTier?: CompatibilityTier
    requiresAntiDProphylaxis?: boolean
    compatibilityWarning?: string | null
}

export interface AllocateBloodBagsRequest {
    bagIds: string[]
    allowEmergencyRhOverride?: boolean
    emergencyOverrideReason?: string
    varianceReason?: string
    allowEmergencyVolumeOverride?: boolean
    emergencyVolumeOverrideReason?: string
    markAsFulfilledWithinTolerance?: boolean
}

export interface AllocatedBagSummaryDto {
    bagId: string
    barcode: string
    bloodType: string
    volumeMl: number
    expiresAt: string
    isExactMatch: boolean
}

export interface AllocateBloodBagsResponse {
    requestId: string
    requestCode: string
    requestItemId: string
    allocatedCount: number
    allocatedVolumeMl: number
    itemAllocatedUnits: number
    itemRequestedUnits: number
    itemAllocatedVolumeMl: number
    itemRequestedVolumeMl: number
    itemIsFulfilledWithinTolerance: boolean
    volumeSeverity: string
    deviationPercent: number
    volumeNote?: string | null
    requestStatus: RequestStatus
    currentStep: number
    allocatedBags: AllocatedBagSummaryDto[]
}

export interface IssuedHandoverBagFilterDto {
    status?: string
    search?: string
    componentType?: string
    bloodType?: string
    rhFactor?: string
    pageNumber?: number
    pageSize?: number
}

export interface IssuedHandoverBagDto {
    bagId: string
    barcode: string
    bloodGroup: string
    componentTypeCode: string
    componentTypeName: string
    volumeMl: number
    collectedAt: string
    expiredAt: string
    status: string
    requestId: string
    requestCode: string
    patientCode: string
    patientName: string
    departmentName?: string | null
    issuedByName?: string | null
    issuedAt?: string | null
    receivedByName?: string | null
}

