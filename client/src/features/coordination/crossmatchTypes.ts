import type { StatusPillTone } from '@/shared/components'
import type { AboGroup, RhValue } from '@/shared/types/medical'
import type { IssuanceMode, RequestStatus, UrgencyLevel } from './types'

export type PatientSampleCondition =
    | 'ACCEPTABLE'
    | 'HEMOLYZED'
    | 'CLOTTED'
    | 'INSUFFICIENT_VOLUME'
    | 'UNLABELED_OR_MISMATCHED'
    | 'EXPIRED'

export type AntibodyScreenResult = 'NEGATIVE' | 'POSITIVE' | 'GRAYZONE'

export type CrossmatchPhaseResult = 'PENDING' | 'COMPATIBLE' | 'INCOMPATIBLE'

export type CrossmatchOverallResult =
    | 'PENDING'
    | 'COMPATIBLE'
    | 'PARTIAL_22C_COMPATIBLE'
    | 'INCOMPATIBLE'

export type CrossmatchQueueMode = 'active' | 'retrospective' | 'all'

export interface CrossmatchQueueFilter {
    mode?: CrossmatchQueueMode
    search?: string
    pageNumber?: number
    pageSize?: number
}

export interface CrossmatchQueueItemDto {
    requestId: string
    requestCode: string
    patientId?: string | null
    patientCode: string
    patientName: string
    patientGender?: string | null
    patientDateOfBirth?: string | null
    patientBloodGroupDisplay: string
    departmentName?: string | null
    doctorName?: string | null
    urgencyLevel: UrgencyLevel
    issuanceMode: IssuanceMode
    issuanceModeText: string
    requestStatus: RequestStatus
    hasRecentTransfusionOrPregnancy: boolean
    createdAt: string
    hasValidSample: boolean
    activeSampleCode?: string | null
    activeSampleExpiresAt?: string | null
    isSampleExpired: boolean
    hasImmunohematologyTest: boolean
    confirmedBloodGroup?: string | null
    antibodyScreenResult?: AntibodyScreenResult | null
    hasUnresolvedDiscrepancy: boolean
    totalAllocatedBags: number
    compatibleBagsCount: number
    partial22CBagsCount: number
    incompatibleBagsCount: number
    pendingCrossmatchBagsCount: number
    needsRetrospectiveFollowup: boolean
}

export interface PatientBloodSampleDto {
    sampleId: string
    sampleCode: string
    patientId: string
    requestId?: string | null
    collectedAt: string
    receivedAt: string
    receivedByName?: string | null
    hasRecentTransfusionOrPregnancy: boolean
    expiresAt?: string | null
    retentionUntil: string
    condition: PatientSampleCondition
    conditionText: string
    isAcceptable: boolean
    isExpired: boolean
    rejectionNotes?: string | null
    storageLocationNote?: string | null
}

export interface PatientImmunohematologyTestDto {
    testId: string
    sampleId: string
    sampleCode: string
    patientId: string
    requestId?: string | null
    aboForward: AboGroup
    aboReverse: AboGroup
    confirmedBloodType: AboGroup
    confirmedRh: RhValue
    confirmedBloodGroup: string
    antibodyScreenResult: AntibodyScreenResult
    antibodyScreenResultText: string
    antibodyDetails?: string | null
    hasHistoricalDiscrepancy: boolean
    discrepancyNotes?: string | null
    isHistoricalDiscrepancyResolved: boolean
    performedByName?: string | null
    performedAt: string
    notes?: string | null
}

export interface CrossmatchTestDto {
    crossmatchId: string
    allocationId: string
    requestId: string
    bagId: string
    bagBarcode: string
    bagBloodGroup: string
    bagComponentName: string
    sampleId: string
    sampleCode: string
    saline22CResult: CrossmatchPhaseResult
    incubation37CResult: CrossmatchPhaseResult
    ahgGelcardResult: CrossmatchPhaseResult
    autoControlResult: CrossmatchPhaseResult
    overallResult: CrossmatchOverallResult
    overallResultText: string
    isRetrospective: boolean
    segmentRetentionUntil?: string | null
    performedByName?: string | null
    performedAt: string
    updatedByName?: string | null
    updatedAt?: string | null
    notes?: string | null
}

export interface CrossmatchAllocationItemDto {
    allocationId: string
    bagId: string
    barcode: string
    bagBloodGroup: string
    componentName: string
    volumeMl: number
    bagExpiredAt?: string | null
    allocationStatus: string
    bagStatus?: string | null
    reservedAt: string
    issuedAt?: string | null
    latestCrossmatch?: CrossmatchTestDto | null
    canDispatchNow: boolean
    dispatchBlockReason?: string | null
}

export interface CrossmatchWorkspaceDto {
    requestId: string
    requestCode: string
    patientId?: string | null
    patientCode: string
    patientName: string
    patientGender?: string | null
    patientDateOfBirth?: string | null
    patientBloodType?: AboGroup | null
    patientRh?: RhValue | null
    patientBloodGroupDisplay: string
    patientHistoricalBloodGroup?: string | null
    patientHasIrregularAntibody: boolean
    patientHistoryNotes?: string | null
    departmentName?: string | null
    doctorName?: string | null
    urgencyLevel: UrgencyLevel
    issuanceMode: IssuanceMode
    issuanceModeText: string
    requestStatus: RequestStatus
    hasRecentTransfusionOrPregnancy: boolean
    physicianEmergencyApproval?: string | null
    diagnosis?: string | null
    createdAt: string
    samples: PatientBloodSampleDto[]
    immunohematologyTests: PatientImmunohematologyTestDto[]
    allocations: CrossmatchAllocationItemDto[]
}

export interface CreatePatientSampleRequest {
    requestId: string
    collectedAt: string
    condition: PatientSampleCondition
    hasRecentTransfusionOrPregnancy?: boolean
    rejectionNotes?: string
    storageLocationNote?: string
}

export interface RecordImmunohematologyTestRequest {
    requestId: string
    sampleId: string
    aboForward: AboGroup
    aboReverse: AboGroup
    confirmedRh: RhValue
    antibodyScreenResult: AntibodyScreenResult
    antibodyDetails?: string
    resolveHistoricalDiscrepancy?: boolean
    discrepancyNotes?: string
    notes?: string
}

export interface RecordCrossmatchTestRequest {
    allocationId: string
    sampleId: string
    saline22CResult: CrossmatchPhaseResult
    incubation37CResult: CrossmatchPhaseResult
    ahgGelcardResult: CrossmatchPhaseResult
    autoControlResult: CrossmatchPhaseResult
    notes?: string
}

export const SAMPLE_CONDITION_OPTIONS: Array<{ value: PatientSampleCondition; label: string }> = [
    { value: 'ACCEPTABLE', label: 'Đạt tiêu chuẩn' },
    { value: 'HEMOLYZED', label: 'Vỡ hồng cầu / tán huyết (Từ chối)' },
    { value: 'CLOTTED', label: 'Mẫu bị đông máu (Từ chối)' },
    { value: 'INSUFFICIENT_VOLUME', label: 'Thiếu thể tích mẫu (Từ chối)' },
    { value: 'UNLABELED_OR_MISMATCHED', label: 'Thiếu nhãn / sai định danh (Từ chối)' },
    { value: 'EXPIRED', label: 'Quá hạn hiệu lực 72 giờ (Từ chối)' },
]

export const CROSSMATCH_PHASE_OPTIONS: Array<{ value: CrossmatchPhaseResult; label: string }> = [
    { value: 'PENDING', label: 'Chưa thực hiện' },
    { value: 'COMPATIBLE', label: 'Hòa hợp' },
    { value: 'INCOMPATIBLE', label: 'Không hòa hợp' },
]

export function getPhaseMeta(phase: CrossmatchPhaseResult): { label: string; tone: StatusPillTone } {
    switch (phase) {
        case 'COMPATIBLE':
            return { label: 'Hòa hợp', tone: 'success' }
        case 'INCOMPATIBLE':
            return { label: 'Không hòa hợp', tone: 'danger' }
        default:
            return { label: 'Chờ làm', tone: 'neutral' }
    }
}

export function getCrossmatchOverallMeta(status?: CrossmatchOverallResult | null): {
    label: string
    tone: StatusPillTone
} {
    switch (status) {
        case 'COMPATIBLE':
            return { label: 'Hòa hợp đầy đủ (3 môi trường)', tone: 'success' }
        case 'PARTIAL_22C_COMPATIBLE':
            return { label: 'Đạt pha 22°C (chờ AHG)', tone: 'warning' }
        case 'INCOMPATIBLE':
            return { label: 'Không hòa hợp', tone: 'danger' }
        case 'PENDING':
            return { label: 'Đang chờ hoàn tất', tone: 'info' }
        default:
            return { label: 'Chưa thực hiện hòa hợp', tone: 'neutral' }
    }
}
