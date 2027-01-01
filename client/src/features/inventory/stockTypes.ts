import type { CompatibilityRuleType, ComponentCode, StorageZone } from './types'

export type BagStatus =
    | 'NEWLY_COLLECTED' | 'READY_TESTING' | 'TESTED_PASSED' | 'AVAILABLE' | 'LOCKED'
    | 'RESERVED' | 'ISSUED' | 'TRANSFUSED' | 'DISCARDED' | 'PROCESSED'

/** BloodBagDto */
export interface BloodBag {
    bagId: string
    barcode: string
    parentBagId?: string | null
    parentBarcode?: string | null
    componentTypeId: string
    componentTypeCode: string
    componentTypeName: string
    bloodType: string
    rhFactor: string
    bloodGroup: string
    volumeMl: number
    status: string
    storageLocationId?: string | null
    storageLocationName?: string | null
    locationZone?: StorageZone | null
    requiresZoneRelocation?: boolean
    blockReasonCode?: string | null
    isTtiBlocked?: boolean
    collectedAt: string
    expiredAt: string
    createdAt: string
    transportHandoverId?: string | null
    transportHandoverCode?: string | null
    transportBoxCode?: string | null
    transportTemperatureMode?: 'COLD_2_TO_6' | 'AMBIENT_20_TO_24_PLT' | string | null
    transportDispatchedTemperatureCelsius?: number | null
    transportDispatchedAt?: string | null
}

export interface BagQuery {
    status?: string
    bloodType?: string
    rhFactor?: string
    componentType?: string
    search?: string
    locationId?: string
    requiresZoneRelocation?: boolean
    onlyTransportDispatched?: boolean
    pageNumber?: number
    pageSize?: number
}

export interface InventoryOverview {
    totalBags: number
    totalVolumeMl: number
    availableBags: number
    reservedBags: number
    expiringSoonBags: number
    disposalPendingBags: number
    testingOrProcessingBags: number
}

export interface InventoryBreakdownItem {
    bloodType: string
    rhFactor: string
    bloodGroup: string
    componentType: string
    componentTypeName?: string | null
    status: string
    totalBags: number
    totalVolumeMl: number
}

export interface InventorySummary {
    summaryDate: string
    overview: InventoryOverview
    breakdown: InventoryBreakdownItem[]
}

export interface ExpiringSoonBag {
    bagId: string
    barcode: string
    bloodType: string
    rhFactor: string
    bloodGroup: string
    componentTypeId: string
    componentTypeCode: string
    componentTypeName: string
    volumeMl: number
    status: string
    storageLocationId?: string | null
    storageLocationName?: string | null
    locationZone?: StorageZone | null
    requiresZoneRelocation?: boolean
    blockReasonCode?: string | null
    isTtiBlocked?: boolean
    collectedAt: string
    expiredAt: string
    daysRemaining: number
    hoursRemaining: number
}

export interface ExpiringQuery {
    daysThreshold?: number
    bloodType?: string
    rhFactor?: string
    componentType?: string
    storageLocationId?: string
    status?: string
    search?: string
    pageNumber?: number
    pageSize?: number
}

export interface LocationQuery {
    search?: string
    zone?: StorageZone
    isFull?: boolean
    isActive?: boolean
    availableOnly?: boolean
    pageNumber?: number
    pageSize?: number
}

export interface StorageLocationInput {
    refrigeratorName: string
    shelfNumber: string
    targetTemperature: number
    zone: StorageZone
    maxCapacity?: number | null
    isFull: boolean
    isActive: boolean
}

export interface BloodComponentTypeConfig {
    componentTypeId: string
    typeCode: ComponentCode
    typeName: string
    lifeDays: number
    storageTemperature: string
    description?: string | null
    minTemp: number
    maxTemp: number
    allowRestock: boolean
    maxOutsideMinutesForRestock?: number | null
    maxRestockCount: number
    compatibilityRuleType: CompatibilityRuleType
}

export type UpdateBloodComponentTypeRequest = Omit<
    BloodComponentTypeConfig,
    'componentTypeId' | 'typeCode'
>

export interface RelocateRequest {
    newStorageLocationId: string
    note?: string
}

export interface RelocateResponse {
    bagId: string
    barcode: string
    previousStorageLocationName?: string | null
    newStorageLocationName: string
    message: string
}

export interface TimelineStep {
    step: number
    statusCode: string
    name: string
    completed: boolean
    timestamp?: string | null
}

export interface BagScan {
    bagId: string
    rowVersion?: number
    barcode: string
    bloodType: string
    rhFactor: string
    bloodGroup: string
    componentType: string
    componentTypeCode: string
    volumeMl: number
    currentStatus: string
    currentStatusLabel: string
    currentStep: number
    nextStatus?: string | null
    nextStatusLabel?: string | null
    nextStep?: number | null
    isLocked: boolean
    isDiscarded: boolean
    isExpired: boolean
    canUnlock?: boolean
    canUnlockToAvailable?: boolean
    unlockBlockReason?: string | null
    expiredAt: string
    collectedAt: string
    locationZone?: StorageZone | null
    requiresZoneRelocation?: boolean
    blockReasonCode?: string | null
    isTtiBlocked?: boolean
    storageLocation?: { locationId: string; locationName: string; zone?: StorageZone } | null
    timeline: TimelineStep[]
}

export interface TransitionRequest {
    barcode: string
    targetStatus: BagStatus
    storageLocationId?: string
    notes?: string
    expectedCurrentStatus?: BagStatus
    expectedRowVersion?: number
    idempotencyKey?: string
}

export interface TransitionResponse {
    barcode: string
    previousStatus: string
    previousStatusLabel: string
    currentStatus: string
    currentStatusLabel: string
    locationZone?: StorageZone | null
    requiresZoneRelocation?: boolean
    blockReasonCode?: string | null
    isTtiBlocked?: boolean
    storageLocation?: { locationId: string; locationName: string; zone?: StorageZone } | null
    updatedAt: string
    message: string
}

export interface StatusLog {
    logId: string
    barcode: string
    bloodGroup: string
    previousStatus: string
    previousStatusName: string
    newStatus: string
    newStatusName: string
    performedBy: string
    notes?: string | null
    timestamp: string
}

export interface StatusLogsResponse {
    total: number
    items: StatusLog[]
}

/** Lệnh chuyển trạng thái bị mất mạng, lưu ở localStorage theo từng userId (TTL 2 giờ). */
export interface OfflineTransition extends TransitionRequest {
    id: string
    idempotencyKey: string
    createdAt: string
    expiresAt: string
    error?: string
}

/** Tối thiểu để đổi vị trí một túi (BloodBag và ExpiringSoonBag đều thỏa). */
export type RelocatableBag = Pick<
    BloodBag,
    | 'bagId'
    | 'barcode'
    | 'bloodGroup'
    | 'componentTypeCode'
    | 'storageLocationId'
    | 'storageLocationName'
    | 'status'
    | 'locationZone'
    | 'requiresZoneRelocation'
    | 'blockReasonCode'
    | 'isTtiBlocked'
>

export type StockCountStatus = 'IN_PROGRESS' | 'COMPLETED' | 'CANCELLED'
export type StockCountItemMatchStatus = 'MATCHED' | 'MISSING' | 'UNEXPECTED' | 'WRONG_LOCATION'

export interface StockCountSessionSummary {
    stockCountId: string
    sessionCode: string
    locationId?: string | null
    locationName: string
    status: StockCountStatus
    expectedBagsCount: number
    scannedBagsCount: number
    matchedBagsCount: number
    missingBagsCount: number
    wrongLocationBagsCount: number
    unexpectedBagsCount: number
    notes?: string | null
    startedBy: string
    startedByName: string
    startedAt: string
    completedBy?: string | null
    completedByName?: string | null
    completedAt?: string | null
}

export interface StockCountItem {
    itemId: string
    bagId?: string | null
    barcode: string
    bloodGroup?: string | null
    componentTypeName?: string | null
    volumeMl?: number | null
    bagStatus?: string | null
    expectedLocationId?: string | null
    expectedLocationName?: string | null
    actualLocationId?: string | null
    actualLocationName?: string | null
    matchStatus: StockCountItemMatchStatus
    scannedAt?: string | null
    scannedByName?: string | null
    notes?: string | null
}

export interface StockCountSessionDetail extends StockCountSessionSummary {
    items: StockCountItem[]
    message?: string | null
}

export interface ScanStockCountResult {
    scannedItem: StockCountItem
    session: StockCountSessionDetail
    message: string
}

export interface CreateStockCountSessionRequest {
    locationId?: string | null
    notes?: string
}

export interface ScanStockCountBarcodeRequest {
    barcode: string
    notes?: string
}

export interface CloseStockCountSessionRequest {
    notes?: string
}