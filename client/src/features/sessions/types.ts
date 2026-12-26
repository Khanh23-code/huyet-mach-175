import type { TargetVolume } from '@/shared/types/medical'

export type { TargetVolume }
export type SessionStatus = 'WAITING_COLLECTION' | 'COMPLETED' | 'ABORTED'
export type BagType = 'SINGLE' | 'DOUBLE' | 'TRIPLE' | 'QUADRUPLE'
export type AnticoagulantType = 'CPD' | 'CPDA_1' | 'CPD_SAGM'
export type TransportTemperatureMode = 'COLD_2_TO_6' | 'AMBIENT_20_TO_24_PLT'
export type TransportHandoverStatus = 'PREPARING' | 'DISPATCHED' | 'RECEIVED'
export type PostDonationReactionSeverity = 'NONE' | 'MILD' | 'MODERATE' | 'SEVERE'

/** SessionQueueItemDto */
export interface SessionQueueItem {
    sessionId: string
    appointmentId: string
    donorCode: string
    donorName: string
    bloodType?: string | null
    rhFactor?: string | null
    targetVolumeMl: TargetVolume
    status: SessionStatus
    screenedAt?: string | null
    doctorName?: string | null
}

export interface SessionQueueQuery {
    date?: string
    campaignId?: string
    status?: SessionStatus
    search?: string
    pageNumber?: number
    pageSize?: number
}

export interface SessionBloodBag {
    bagId: string
    barcode: string
    bloodGroup: string
    volumeMl: number
    collectedAt: string
    expiredAt?: string | null
    status: string
    bagLotId?: string | null
    bagLotNumber?: string | null
    bagType?: string | null
    anticoagulantType?: string | null
}

export interface SessionDonor {
    donorId: string
    donorCode: string
    fullName: string
    citizenId: string
    gender: string
    bloodType?: string | null
    rhFactor?: string | null
}

export interface SessionScreeningSummary {
    weightKg?: number | null
    bloodPressure?: string | null
    pulse?: number | null
    hemoglobinLevel?: number | null
    clinicalNotes?: string | null
    doctorName?: string | null
    screenedAt?: string | null
}

export interface SessionDetail {
    sessionId: string
    appointmentId: string
    status: SessionStatus
    targetVolumeMl: TargetVolume
    actualVolumeMl?: number | null
    collectionIncident?: string | null
    phlebotomistId?: string | null
    phlebotomistName?: string | null
    completedAt?: string | null
    needleInAt?: string | null
    needleOutAt?: string | null
    collectionDurationSeconds?: number | null
    isSlowCollectionWarning?: boolean
    sampleTubeVerified?: boolean
    sampleTubeVerifiedAt?: string | null
    postDonationReactionSeverity?: PostDonationReactionSeverity | null
    postDonationReaction?: string | null
    restConfirmedAt?: string | null
    restConfirmedByName?: string | null
    certificateIssuedAt?: string | null
    transportHandoverId?: string | null
    transportHandoverCode?: string | null
    campaignName?: string | null
    bloodBagBarcode?: string | null
    bloodBag?: SessionBloodBag | null
    donor: SessionDonor
    screeningSummary: SessionScreeningSummary
}

export interface StartCollectionResponse {
    sessionId: string
    bagId: string
    barcode: string
    bloodGroup: string
    volumeMl: number
    collectedAt: string
    expiredAt?: string | null
    needleInAt?: string | null
    bagLotId?: string | null
    bagLotNumber?: string | null
    bagType?: string | null
    anticoagulantType?: string | null
    status: string
    isNewBag: boolean
    message: string
}

export interface UpdateCollectionRequest {
    status: Exclude<SessionStatus, 'WAITING_COLLECTION'>
    actualVolumeMl?: number
    collectionIncident?: string
    confirmSampleTubeBarcode?: string
}

export interface CollectionResponse {
    sessionId: string
    status: SessionStatus
    actualVolumeMl?: number | null
    completedAt: string
    needleInAt?: string | null
    needleOutAt?: string | null
    collectionDurationSeconds?: number | null
    isSlowCollectionWarning?: boolean
    bloodBagId?: string | null
    message: string
}

export interface PostDonationRequest {
    reactionSeverity?: PostDonationReactionSeverity
    postDonationReaction?: string
    confirmRestCompleted?: boolean
    issueCertificate?: boolean
}

export interface BagLot {
    bagLotId: string
    lotNumber: string
    bagType: BagType
    anticoagulantType: AnticoagulantType
    wholeBloodLifeDays: number
    expiryDate: string
    isExpired: boolean
    manufacturer: string
    notes?: string | null
    isActive: boolean
    usedBagCount: number
    createdAt: string
}

export interface CreateBagLotRequest {
    lotNumber: string
    bagType: BagType
    anticoagulantType: AnticoagulantType
    expiryDate: string
    manufacturer: string
    notes?: string
}

export interface EligibleTransportSession {
    sessionId: string
    campaignId?: string | null
    campaignName?: string | null
    donorName: string
    bagBarcode: string
    bloodGroup: string
    volumeMl: number
    bagLotNumber?: string | null
    completedAt?: string | null
    isSlowCollectionWarning: boolean
}

export interface TransportHandoverItem {
    sessionId: string
    donorName: string
    bagBarcode: string
    bloodGroup: string
    volumeMl: number
    bagLotNumber?: string | null
    completedAt?: string | null
}

export interface TransportHandover {
    transportHandoverId: string
    handoverCode: string
    campaignId?: string | null
    campaignName?: string | null
    boxCode: string
    temperatureMode: TransportTemperatureMode
    dispatchedTemperatureCelsius: number
    status: TransportHandoverStatus
    dispatchedBy: string
    dispatchedByName?: string | null
    dispatchedAt: string
    receivedBy?: string | null
    receivedByName?: string | null
    receivedAt?: string | null
    receivedTemperatureCelsius?: number | null
    notes?: string | null
    totalBags: number
    totalVolumeMl: number
    items: TransportHandoverItem[]
}

export interface CreateTransportHandoverRequest {
    campaignId?: string
    boxCode: string
    temperatureMode: TransportTemperatureMode
    dispatchedTemperatureCelsius: number
    notes?: string
    sessionIds: string[]
}

export interface ReceiveTransportHandoverRequest {
    receivedTemperatureCelsius: number
    notes?: string
}
