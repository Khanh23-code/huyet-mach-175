import type { AboGroup, RhValue } from '@/shared/types/medical'
import type { ReturnBatchStatus } from '@/shared/types/handover'
export type {
    ConfirmHandoverSessionRequest,
    ConfirmReceiveHandoverBatchRequest,
    CreateAndDispatchReturnBatchRequest,
    CreateReturnBatchItemRequest,
    HandoverSessionDto,
    HandoverSessionItemDto,
    HandoverSessionStatus,
    PendingHandoverSessionFilter,
    ReceiveReturnBatchRequest,
    ReturnBatchChecklistDto,
    ReturnBatchDto,
    ReturnBatchFilter,
    ReturnBatchItemDto,
    ReturnBatchStatus,
} from '@/shared/types/handover'

export type BloodType = AboGroup // 'A' | 'B' | 'AB' | 'O'
export type RhFactor = RhValue // 'POSITIVE' | 'NEGATIVE'

export type UrgencyLevel = 'ROUTINE' | 'URGENT' | 'EMERGENCY'

export type IssuanceMode = 'FULL_CROSSMATCH' | 'URGENT_PENDING_AHG' | 'EMERGENCY_BYPASS'

export type RequestStatus = 'DRAFT' | 'PENDING' | 'READY' | 'COMPLETED' | 'REJECTED'

export type ComponentCode = 'WB' | 'PRBC' | 'FFP' | 'PLT'

export type AllocationStatus = 'RESERVED' | 'ISSUED' | 'COMPLETED' | 'RETURNED' | 'CANCELLED'

export type ReturnFinalAction = 'PENDING_INSPECTION' | 'RESTOCK' | 'DISCARD' | 'CANCELLED'

export interface ClinicalBloodRequestDto {
    requestId: string
    requestCode: string
    departmentName?: string | null
    patientId?: string | null
    patientCode: string
    patientName: string
    patientGender?: string | null
    patientDateOfBirth?: string | null
    patientBloodType?: BloodType | null
    patientRh?: RhFactor | null
    hasRecentTransfusionOrPregnancy?: boolean
    issuanceMode?: IssuanceMode
    issuanceModeText?: string
    physicianEmergencyApproval?: string | null
    totalRequestedUnits: number
    totalAllocatedUnits: number
    totalRequestedVolumeMl: number
    totalAllocatedVolumeMl: number
    urgencyLevel: UrgencyLevel
    status: RequestStatus
    currentStep: number
    diagnosis?: string | null
    createdAt: string
}

export interface ClinicalBloodRequestFilter {
    search?: string
    urgencyLevel?: string
    status?: string
    pageNumber?: number
    pageSize?: number
}

export interface CreateBloodRequestItemDto {
    componentTypeId: string
    requestedVolumeMl: number
    requestedUnits?: number
}

export interface CreateBloodRequestDto {
    patientId?: string | null
    patientCode: string
    patientName: string
    patientGender?: string | null
    patientDateOfBirth?: string | null
    patientBloodType?: BloodType | null
    patientRh?: RhFactor | null
    urgencyLevel: UrgencyLevel
    hasRecentTransfusionOrPregnancy?: boolean
    issuanceMode?: IssuanceMode
    physicianEmergencyApproval?: string | null
    diagnosis?: string
    isDraft: boolean
    items: CreateBloodRequestItemDto[]
}

export type UpdateBloodRequestDto = Omit<CreateBloodRequestDto, 'isDraft'>

export interface CreateBloodRequestResponse {
    requestId: string
    requestCode: string
    status: RequestStatus
    createdAt: string
}

export interface SubmitBloodRequestResponse {
    requestId: string
    requestCode: string
    status: RequestStatus
    currentStep: number
    submittedAt: string
}

export interface BloodRequestItemDetailDto {
    requestItemId: string
    componentTypeId: string
    componentCode: ComponentCode
    componentName: string
    requestedUnits: number
    allocatedUnits: number
    requestedVolumeMl: number
    allocatedVolumeMl: number
    remainingVolumeMl: number
    isFulfilledWithinTolerance: boolean
    isFulfilled: boolean
}

export interface BloodRequestAllocationDto {
    allocationId: string
    bagId: string
    barcode: string
    componentTypeId: string
    componentCode?: ComponentCode
    componentName: string
    bloodType?: BloodType
    rhFactor?: RhFactor
    volumeMl: number
    expiredAt?: string
    bagStatus?: string
    status: AllocationStatus
    reservedAt?: string
    reservationExpiresAt?: string | null
    reservedByName?: string
    issuedAt?: string
    issuedByName?: string
    receivedByName?: string
    crossmatchStatus?: 'PENDING' | 'COMPATIBLE' | 'PARTIAL_22C_COMPATIBLE' | 'INCOMPATIBLE' | null
    crossmatchStatusText?: string | null
}

export interface BloodRequestDetailDto {
    requestId: string
    requestCode: string
    doctorId?: string
    doctorName?: string
    departmentId?: string
    departmentName?: string
    patientId?: string | null
    patientCode: string
    patientName: string
    patientGender?: string | null
    patientDateOfBirth?: string | null
    patientBloodType?: BloodType | null
    patientRh?: RhFactor | null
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

export interface TransfusionScanDto {
    allocationId: string
    bagId: string
    barcode: string
    componentTypeId: string
    componentCode: ComponentCode
    componentName: string
    bloodType: string
    volumeMl: number
    expiredAt: string
    isExpired: boolean
    bagStatus: string
    requestId: string
    requestCode: string
    patientName: string
    patientCode: string
    patientBloodType: string
    departmentName?: string | null
    doctorName?: string | null
    isOwnRequest: boolean
    issuedAt?: string | null
    receivedByName?: string | null
}

export interface ConfirmTransfusionRequest {
    barcode: string
    allocationId?: string
    expectedPatientCode: string
}

export interface ConfirmTransfusionResponse {
    bagId: string
    barcode: string
    bagStatus: string
    allocationId: string
    requestId: string
    requestCode: string
    patientCode: string
    patientName: string
    patientBloodType: string
    bloodType: string
    componentName: string
    confirmedById: string
    confirmedByName?: string | null
    transfusedAt: string
}

export interface BloodReturnChecklistDto {
    isUnusedFullVolume: boolean
    isBagIntact: boolean
    isLabelClear: boolean
    isStoredUnder30Mins: boolean
}

export interface CreateBloodReturnRequest {
    allocationId: string
    returnReason: string
    checklist: BloodReturnChecklistDto
}

export interface CreateBloodReturnResponse {
    returnId: string
    returnCode: string
    bloodReturnBatchId?: string | null
    batchCode?: string | null
    batchStatus?: ReturnBatchStatus | null
    allocationId: string
    requestId: string
    requestCode: string
    patientCode: string
    patientName: string
    bagId: string
    barcode: string
    componentName: string
    bloodType: string
    volumeMl?: number
    returnReason: string
    qualified: boolean
    finalAction: ReturnFinalAction
    bagStatus: string
    returnedById: string
    returnedByName?: string
    processedAt: string
    isEligibleForRestockEvaluation: boolean
    warningFlags: string[]
}

export interface CancelBloodReturnRequest {
    cancelReason?: string
}

export interface CancelBloodReturnResponse {
    returnId: string
    returnCode: string
    allocationId: string
    bagId: string
    barcode: string
    finalAction: ReturnFinalAction
    bagStatus: string
    cancelReason?: string | null
    cancelledById: string
    cancelledByName?: string | null
    cancelledAt: string
}

export interface PendingBloodReturnFilter {
    search?: string
    pageNumber?: number
    pageSize?: number
}

export interface PendingBloodReturnDto {
    returnId: string
    returnCode: string
    bloodReturnBatchId?: string | null
    batchCode?: string | null
    batchStatus?: ReturnBatchStatus | null
    allocationId: string
    bagId: string
    barcode: string
    componentCode: ComponentCode
    componentName: string
    bloodType: string
    volumeMl: number
    expiredAt: string
    isExpired: boolean
    requestId: string
    requestCode: string
    patientCode: string
    patientName: string
    departmentName?: string
    returnedById: string
    returnedByName?: string
    returnReason: string
    finalAction: ReturnFinalAction
    bagStatus: string
    processedAt: string
    allowRestock?: boolean
    previousRestockCount?: number
    maxRestockCount?: number
    maxOutsideMinutesForRestock?: number | null
    minTemp?: number
    maxTemp?: number
    storageTemperatureLabel?: string
    requiresMandatoryDiscard?: boolean
    mandatoryDiscardReasons?: string[]
    clinicalChecklistWarnings?: string[]
}

export interface ComponentTypeOption {
    componentTypeId: string
    typeCode: string
    typeName: string
    lifeDays?: number
    storageTemperature?: string
    description?: string
}

export interface PatientDto {
    patientId: string
    patientCode: string
    fullName: string
    dateOfBirth?: string | null
    age?: number | null
    gender?: string | null
    confirmedBloodType?: BloodType | null
    confirmedRh?: RhFactor | null
    confirmedBloodGroupDisplay?: string | null
    hasIrregularAntibody: boolean
    historyNotes?: string | null
    createdAt: string
    updatedAt?: string | null
}

export interface PatientFilterDto {
    search?: string
    pageNumber?: number
    pageSize?: number
}

export interface CreatePatientRequest {
    patientCode: string
    fullName: string
    dateOfBirth?: string | null
    gender?: string | null
    hasIrregularAntibody?: boolean
    historyNotes?: string | null
}

export interface UpdatePatientRequest {
    fullName: string
    dateOfBirth?: string | null
    gender?: string | null
    hasIrregularAntibody?: boolean
    historyNotes?: string | null
}

export interface EligibleReturnBag {
    allocationId: string
    bagId: string
    barcode: string
    componentCode?: ComponentCode | string
    componentName: string
    bloodType: string
    volumeMl: number
    expiredAt?: string
    isExpired: boolean
    requestId: string
    requestCode: string
    patientCode: string
    patientName: string
    allocationStatus: AllocationStatus
    bagStatus: 'ISSUED'
    issuedAt?: string
    receivedByName?: string
    isReceivedAtClinical: boolean
}

export interface IneligibleReturnBag {
    allocationId: string
    bagId: string
    barcode: string
    componentName: string
    bloodType: string
    volumeMl: number
    requestCode: string
    patientCode: string
    patientName: string
    allocationStatus: AllocationStatus
    bagStatus?: string
    ineligibleReason: string
}

export interface EligibleReturnBagsResponse {
    eligibleBags: EligibleReturnBag[]
    ineligibleBags: IneligibleReturnBag[]
}

