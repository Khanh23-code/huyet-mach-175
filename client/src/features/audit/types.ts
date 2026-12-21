export type AuditActionType = 'INSERT' | 'UPDATE' | 'DELETE' | 'STATUS_CHANGE'

export interface AuditLogFilter {
    tableName?: string
    actionType?: AuditActionType
    performedBy?: string
    recordId?: string
    fromDate?: string
    toDate?: string
    search?: string
    pageNumber?: number
    pageSize?: number
}

export interface AuditLogItem {
    logId: string
    tableName: string
    recordId: string
    actionType: AuditActionType | string
    oldState?: string | null
    newState: string
    performedBy?: string | null
    performedByName?: string | null
    performedByUsername?: string | null
    ipAddress?: string | null
    changeReason?: string | null
    correlationId?: string | null
    createdAt: string
}

export interface BagStatusAuditFilter {
    barcode?: string
    fromStatus?: string
    toStatus?: string
    fromDate?: string
    toDate?: string
    search?: string
    pageNumber?: number
    pageSize?: number
}

export interface BagStatusAuditItem {
    logId: string
    bagId: string
    barcode: string
    bloodGroup: string
    fromStatus: string
    toStatus: string
    performedById?: string | null
    performedByName?: string | null
    auditLogId?: string | null
    notes?: string | null
    reasonCode?: string | null
    temperature?: number | null
    createdAt: string
}
