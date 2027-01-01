import type { BagLabSummary, BagSource, SourceFilterValue } from './bagSource'

export type ChildCode = 'PRBC' | 'FFP' | 'PLT'
export type ComponentCode = 'WB' | ChildCode
export type StorageZone = 'QUARANTINE' | 'RELEASED' | 'DISPOSAL_HOLD'
export type CompatibilityRuleType = 'RBC' | 'PLASMA' | 'PLATELET'

export interface StorageLocation {
    locationId: string
    refrigeratorName: string
    shelfNumber: string
    targetTemperature: number
    zone: StorageZone
    maxCapacity?: number | null
    isFull: boolean
    isActive: boolean
    currentBagsCount: number
    expiringSoonBagsCount: number
    latestRecordedTemperature?: number | null
    latestRecordedAt?: string | null
    latestTempOutOfRange?: boolean
    hasOpenExcursion?: boolean
}

export interface StorageTemperatureLog {
    logId: string
    locationId: string
    locationName: string
    targetTemperature: number
    recordedTemperature: number
    isOutOfRange: boolean
    allowedRangeLabel: string
    recordedBy: string
    recordedByName: string
    recordedAt: string
    notes?: string | null
}

export interface RecordStorageTemperatureRequest {
    recordedTemperature: number
    recordedAt?: string
    notes?: string
}

export type ColdChainIncidentStatus = 'OPEN' | 'RESOLVED'

export interface ColdChainExcursionIncident {
    incidentId: string
    incidentCode: string
    locationId: string
    locationName: string
    targetTemperature: number
    observedTemperature: number
    startedAt: string
    detectedAt: string
    affectedBagsCount: number
    status: ColdChainIncidentStatus
    reason: string
    resolutionNotes?: string | null
    reportedBy: string
    reportedByName: string
    resolvedBy?: string | null
    resolvedByName?: string | null
    resolvedAt?: string | null
    createdAt: string
    message?: string | null
}

export interface QuarantineExcursionRequest {
    observedTemperature: number
    startedAt: string
    reason: string
}

export interface ResolveColdChainIncidentRequest {
    postRepairTemperature: number
    resolutionNotes: string
}

/** Rút gọn từ BloodBagDto, dùng để giải thích vì sao túi không điều chế được. */
export interface BloodBagLite {
    bagId: string
    barcode: string
    bloodGroup: string
    componentTypeCode: string
    status: string
}

export interface ReceiveBloodBagRequest {
    barcode: string
    receivedTemperature: number
    storageLocationId: string
    intendedForPlatelets?: boolean
}

export interface ReceiveBloodBagResponse {
    bagId: string
    barcode: string
    status: string
    storageLocationId: string
    storageLocationName: string
    receivedTemperature: number
    receivedAt: string
    receivedBy: string
    message: string
}

export interface RegisterExternalRequest {
    externalUnitName: string
    externalCode: string
    componentTypeCode: ComponentCode
    externalDin?: string
    externalProductCode?: string
    bloodType: 'A' | 'B' | 'AB' | 'O'
    rhFactor: 'POSITIVE' | 'NEGATIVE'
    volumeMl: number
    collectedAt: string // ISO UTC
    expiredAt?: string // ISO UTC
    receivedTemperature: number
    storageLocationId: string
    intakeInspectionNote?: string
}

export interface RegisterExternalResponse {
    bagId: string
    barcode: string
    componentTypeCode?: string
    componentTypeName: string
    bloodGroup: string
    volumeMl: number
    status: string
    externalUnitName: string
    externalCode: string
    externalDin?: string | null
    externalProductCode?: string | null
    isConfirmatoryTyped?: boolean
    intakeInspectionNote?: string | null
    storageLocationId: string
    storageLocationName: string
    receivedTemperature: number
    collectedAt: string
    expiredAt: string
    receivedAt: string
    receivedBy: string
    message: string
}

export interface ProcessingQueueItem {
    bagId: string
    barcode: string
    donorCode?: string | null
    donorName?: string | null
    componentTypeCode: string
    componentTypeName: string
    volumeMl: number
    bloodType: string
    rhFactor: string
    bloodGroup: string
    storageLocationId?: string | null
    storageLocationName?: string | null
    collectedAt: string
    testedAt?: string | null
    expiredAt: string
    isExpired: boolean
    status: string
    source: BagSource
    labTest?: BagLabSummary | null
}

export interface ProcessingQueueQuery {
    search?: string
    sourceType?: SourceFilterValue
    pageNumber?: number
    pageSize?: number
}

export interface ComponentTypeOption {
    componentTypeId: string
    typeCode: string
    typeName: string
    lifeDays: number
    storageTemperature: string
    minTemp?: number
    maxTemp?: number
}

export interface SeparateRequest {
    parentBarcode: string
    components: { componentType: ChildCode; volumeMl: number; storageLocationId: string }[]
}

export interface DerivedComponent {
    bagId: string
    barcode: string
    componentTypeCode: string
    componentTypeName: string
    bloodGroup: string
    volumeMl: number
    status: string
    storageLocationId: string
    storageLocationName: string
    collectedAt: string
    expiredAt: string
}

export interface SeparateResponse {
    parentBagId: string
    parentBarcode: string
    parentStatus: string
    processedAt: string
    technicianId: string
    technicianName: string
    derivedComponents: DerivedComponent[]
    message: string
}