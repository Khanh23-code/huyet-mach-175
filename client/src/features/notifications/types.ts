export type NotificationPriority = 'Normal' | 'Critical'

export interface NotificationItem {
    id: string
    title: string
    content: string
    notificationType: string
    sourceModule: string
    resourceType?: string | null
    resourceId?: string | null
    actionPath?: string | null
    priority: NotificationPriority
    isRead: boolean
    createdAt: string
    readAt?: string | null
    expiresAt?: string | null
    requiresAck?: boolean
    acknowledgedAt?: string | null
    acknowledgedBy?: string | null
}

export interface NotificationInboxPage {
    items: NotificationItem[]
    totalCount: number
    unreadCount: number
    pageNumber: number
    pageSize: number
    unacknowledgedCriticalCount?: number
}

export interface UnreadCountResponse {
    count: number
    unacknowledgedCriticalCount?: number
}

export interface MarkNotificationReadResponse {
    id: string
    isRead: boolean
    readAt?: string | null
}

export interface AcknowledgeNotificationResponse {
    id: string
    isRead: boolean
    readAt?: string | null
    acknowledgedAt: string
    acknowledgedBy: string
}

export interface MarkAllNotificationsReadResponse {
    updatedCount: number
}

export interface NotificationRealtimePayload {
    id: string
    title: string
    content: string
    notificationType: string
    sourceModule: string
    actionPath?: string | null
    priority: NotificationPriority
    requiresAck: boolean
    createdAt: string
}

export interface ListNotificationsParams {
    unreadOnly?: boolean
    unacknowledgedOnly?: boolean
    priority?: NotificationPriority
    sourceModule?: string
    pageNumber?: number
    pageSize?: number
}
