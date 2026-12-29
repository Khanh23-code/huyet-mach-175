import type { BagSource, SourceFilterValue } from './bagSource'
import type { StorageZone } from './types'

export type TestResultValue = 'NEGATIVE' | 'POSITIVE' | 'GRAYZONE'
export type AboType = 'A' | 'B' | 'AB' | 'O'
export type RhValue = 'POSITIVE' | 'NEGATIVE'

export type IndicatorKey =
    | 'hivResult'
    | 'hbvResult'
    | 'hcvResult'
    | 'syphilisResult'
    | 'malariaResult'
    | 'irregularAntibody'
    | 'natHiv'
    | 'natHbv'
    | 'natHcv'

export interface LabQueueItem {
    bagId: string
    barcode: string
    donorCode?: string | null
    donorName?: string | null
    componentTypeCode: string
    componentTypeName: string
    volumeMl: number
    expectedBloodType: string
    expectedRhFactor: string
    expectedBloodGroup: string
    isDonorLabConfirmedBloodGroup?: boolean
    donorConfirmedBloodGroup?: string | null
    isExternal?: boolean
    storageLocationId?: string | null
    storageLocationName?: string | null
    collectedAt: string
    expiredAt: string
    isExpired: boolean
    status: string
    source: BagSource
}

export interface LabQueueQuery {
    search?: string
    sourceType?: SourceFilterValue
    pageNumber?: number
    pageSize?: number
}

export interface RecordLabTestRequest {
    barcode: string
    hivResult: TestResultValue
    hbvResult: TestResultValue
    hcvResult: TestResultValue
    syphilisResult: TestResultValue
    malariaResult: TestResultValue
    irregularAntibody: TestResultValue
    natHiv: TestResultValue
    natHbv: TestResultValue
    natHcv: TestResultValue
    scoValue?: number | null
    iqcPassed: boolean
    aboForward: AboType
    aboReverse: AboType
    weakDResult?: TestResultValue | null
    confirmedBloodType: AboType
    confirmedRhFactor: RhValue
    serumSampleLocation?: string
    notes?: string
}

export interface ApproveLabTestRequest {
    resolveBloodGroupDiscrepancy?: boolean
    notes?: string
}

export interface LabTestResult {
    testId: string
    bagId: string
    barcode: string
    hivResult: string
    hbvResult: string
    hcvResult: string
    syphilisResult: string
    malariaResult?: string | null
    irregularAntibody: string
    natHiv?: string | null
    natHbv?: string | null
    natHcv?: string | null
    scoValue?: number | null
    iqcPassed: boolean
    aboForward?: string | null
    aboReverse?: string | null
    weakDResult?: string | null
    confirmedBloodType: string
    confirmedRhFactor: string
    confirmedBloodGroup: string
    hasBloodGroupDiscrepancy: boolean
    overallConclusion: 'PASSED' | 'FAILED' | 'INCONCLUSIVE'
    newBagStatus: string
    discardReason?: string | null
    locationZone?: StorageZone | null
    requiresZoneRelocation?: boolean
    serumSampleLocation?: string | null
    sampleRetentionUntil?: string | null
    din?: string | null
    notes?: string | null
    technicianId: string
    technicianName: string
    testedAt: string
    isApproved: boolean
    approvedBy?: string | null
    approvedByName?: string | null
    approvedAt?: string | null
    donorName?: string | null
    donorConfirmedBloodGroup?: string | null
    componentTypeName?: string | null
    volumeMl?: number | null
    message: string
}

export interface ExternalPendingRetypingItem {
    bagId: string
    barcode: string
    externalUnitName: string
    externalCode: string
    externalDin?: string | null
    externalProductCode?: string | null
    componentTypeCode: string
    componentTypeName: string
    labelBloodType: string
    labelRhFactor: string
    labelBloodGroup: string
    volumeMl: number
    receivedTemperature?: number | null
    storageLocationName?: string | null
    collectedAt: string
    expiredAt: string
    intakeInspectionNote?: string | null
    isExpired: boolean
}

export interface ConfirmExternalBloodGroupRequest {
    aboForward: AboType
    aboReverse: AboType
    confirmedRhFactor: RhValue
    weakDResult?: TestResultValue | null
    notes?: string
}

export interface ConfirmExternalBloodGroupResponse {
    bagId: string
    barcode: string
    labelBloodGroup: string
    confirmedBloodGroup: string
    matched: boolean
    newStatus: string
    confirmatoryTypedAt: string
    confirmatoryTypedByName: string
    message: string
}
