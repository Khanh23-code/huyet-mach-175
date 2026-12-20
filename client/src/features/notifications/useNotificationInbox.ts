import { useEffect } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import { App, message } from 'antd'
import { useAuthStore } from '@/features/auth/authStore'
import { parseApiError } from '@/services/apiError'
import { notificationsApi } from './notificationsApi'
import type {
    NotificationInboxPage,
    NotificationPriority,
    NotificationRealtimePayload,
    UnreadCountResponse,
} from './types'

const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL || 'http://localhost:5208').replace(/\/+$/, '')

export const notificationKeys = {
    all: (userId?: string) => ['notifications', userId ?? 'anonymous'] as const,
    unreadCount: (userId?: string) => [...notificationKeys.all(userId), 'unread-count'] as const,
    unackedCritical: (userId?: string) => [...notificationKeys.all(userId), 'unacked-critical'] as const,
    lists: (userId?: string) => [...notificationKeys.all(userId), 'list'] as const,
    list: (
        userId: string | undefined,
        unreadOnly: boolean,
        pageNumber: number,
        pageSize: number,
        priority?: NotificationPriority,
        sourceModule?: string,
    ) =>
        [
            ...notificationKeys.lists(userId),
            {
                unreadOnly,
                pageNumber,
                pageSize,
                priority: priority ?? null,
                sourceModule: sourceModule ?? null,
            },
        ] as const,
}

function useCurrentNotificationUserKey() {
    return useAuthStore((s) => s.user?.userId ?? s.user?.id ?? s.user?.username ?? 'authenticated')
}

export function useUnreadNotificationCount() {
    const userKey = useCurrentNotificationUserKey()
    const accessToken = useAuthStore((s) => s.accessToken)
    const enabled = Boolean(accessToken)

    return useQuery({
        queryKey: notificationKeys.unreadCount(userKey),
        queryFn: notificationsApi.unreadCount,
        enabled,
        refetchInterval: 60_000,
        refetchIntervalInBackground: false,
        refetchOnWindowFocus: true,
        staleTime: 15_000,
    })
}

export function useUnacknowledgedCriticalAlerts() {
    const userKey = useCurrentNotificationUserKey()
    const accessToken = useAuthStore((s) => s.accessToken)
    const enabled = Boolean(accessToken)

    return useQuery({
        queryKey: notificationKeys.unackedCritical(userKey),
        queryFn: () =>
            notificationsApi.list({
                unacknowledgedOnly: true,
                pageNumber: 1,
                pageSize: 10,
            }),
        enabled,
        refetchInterval: 60_000,
        refetchIntervalInBackground: false,
        refetchOnWindowFocus: true,
        staleTime: 10_000,
    })
}

/**
 * Kết nối SignalR real-time tới /hubs/notifications cho người dùng đang đăng nhập.
 * Nên gọi 1 lần duy nhất tại AppLayout.
 */
export function useNotificationRealtime() {
    const queryClient = useQueryClient()
    const { notification } = App.useApp()
    const userKey = useCurrentNotificationUserKey()
    const accessToken = useAuthStore((s) => s.accessToken)

    useEffect(() => {
        if (!accessToken) return

        let stopped = false
        const connection = new HubConnectionBuilder()
            .withUrl(`${API_BASE_URL}/hubs/notifications`, {
                accessTokenFactory: () => useAuthStore.getState().accessToken ?? '',
            })
            .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
            .configureLogging(LogLevel.Warning)
            .build()

        connection.on('ReceiveNotification', (payload: NotificationRealtimePayload) => {
            void queryClient.invalidateQueries({ queryKey: notificationKeys.all(userKey) })

            if (!payload.requiresAck) {
                notification.info({
                    title: payload.title,
                    description: payload.content,
                    placement: 'topRight',
                    duration: 5,
                })
            }
        })

        connection.onreconnected(() => {
            void queryClient.invalidateQueries({ queryKey: notificationKeys.all(userKey) })
        })

        const start = async () => {
            try {
                await connection.start()
            } catch {
                // Nếu mạng chập chờn khi mở app, fallback polling 60s vẫn duy trì hoạt động bình thường
            }
        }

        if (!stopped) {
            void start()
        }

        return () => {
            stopped = true
            void connection.stop()
        }
    }, [accessToken, notification, queryClient, userKey])
}

export interface UseNotificationListOptions {
    unreadOnly?: boolean
    priority?: NotificationPriority
    sourceModule?: string
    pageNumber?: number
    pageSize?: number
    enabled?: boolean
}

export function useNotificationList(options: UseNotificationListOptions = {}) {
    const userKey = useCurrentNotificationUserKey()
    const accessToken = useAuthStore((s) => s.accessToken)
    const unreadOnly = options.unreadOnly ?? false
    const pageNumber = options.pageNumber ?? 1
    const pageSize = options.pageSize ?? 12
    const priority = options.priority
    const sourceModule = options.sourceModule
    const isEnabled = Boolean(accessToken) && (options.enabled ?? true)

    return useQuery({
        queryKey: notificationKeys.list(userKey, unreadOnly, pageNumber, pageSize, priority, sourceModule),
        queryFn: () =>
            notificationsApi.list({
                unreadOnly,
                priority,
                sourceModule,
                pageNumber,
                pageSize,
            }),
        enabled: isEnabled,
        refetchOnWindowFocus: true,
    })
}

export function useNotificationActions() {
    const queryClient = useQueryClient()
    const userKey = useCurrentNotificationUserKey()

    const markReadMutation = useMutation({
        mutationFn: (id: string) => notificationsApi.markRead(id),
        onMutate: async (id: string) => {
            const rootKey = notificationKeys.all(userKey)
            await queryClient.cancelQueries({ queryKey: rootKey })

            const previousUnread = queryClient.getQueryData<UnreadCountResponse>(
                notificationKeys.unreadCount(userKey),
            )
            const previousLists = queryClient.getQueriesData<NotificationInboxPage>({
                queryKey: notificationKeys.lists(userKey),
            })

            const nowIso = new Date().toISOString()

            queryClient.setQueryData<UnreadCountResponse>(
                notificationKeys.unreadCount(userKey),
                (old) => (old ? { ...old, count: Math.max(0, old.count - 1) } : { count: 0 }),
            )

            for (const [key, page] of previousLists) {
                if (!page) continue
                const target = page.items.find((item) => item.id === id)
                if (!target || target.isRead) continue

                const filterMeta = key[3] as { unreadOnly?: boolean } | undefined
                const isUnreadOnlyFilter = Boolean(filterMeta?.unreadOnly)

                queryClient.setQueryData<NotificationInboxPage>(key, {
                    ...page,
                    unreadCount: Math.max(0, page.unreadCount - 1),
                    totalCount: isUnreadOnlyFilter ? Math.max(0, page.totalCount - 1) : page.totalCount,
                    items: isUnreadOnlyFilter
                        ? page.items.filter((item) => item.id !== id)
                        : page.items.map((item) =>
                              item.id === id ? { ...item, isRead: true, readAt: nowIso } : item,
                          ),
                })
            }

            return { previousUnread, previousLists }
        },
        onError: (err, _id, context) => {
            if (context?.previousUnread) {
                queryClient.setQueryData(notificationKeys.unreadCount(userKey), context.previousUnread)
            }
            if (context?.previousLists) {
                for (const [key, data] of context.previousLists) {
                    queryClient.setQueryData(key, data)
                }
            }
            message.error(parseApiError(err).message || 'Không thể đánh dấu đã đọc. Vui lòng thử lại.')
        },
        onSettled: () => {
            void queryClient.invalidateQueries({ queryKey: notificationKeys.all(userKey) })
        },
    })

    const acknowledgeMutation = useMutation({
        mutationFn: (id: string) => notificationsApi.acknowledge(id),
        onSuccess: () => {
            message.success('Đã xác nhận tiếp nhận cảnh báo khẩn.')
        },
        onError: (err) => {
            message.error(parseApiError(err).message || 'Không thể xác nhận cảnh báo khẩn.')
        },
        onSettled: () => {
            void queryClient.invalidateQueries({ queryKey: notificationKeys.all(userKey) })
        },
    })

    const markAllReadMutation = useMutation({
        mutationFn: () => notificationsApi.markAllRead(),
        onSuccess: (res) => {
            if (res.updatedCount === 0) {
                message.info('Không có thông báo thường nào cần đánh dấu (cảnh báo khẩn cần bấm Xác nhận riêng).')
            }
        },
        onError: () => {
            message.error('Không thể đánh dấu tất cả thông báo là đã đọc.')
        },
        onSettled: () => {
            void queryClient.invalidateQueries({ queryKey: notificationKeys.all(userKey) })
        },
    })

    return {
        markRead: markReadMutation.mutate,
        markReadAsync: markReadMutation.mutateAsync,
        isMarkingRead: markReadMutation.isPending,
        acknowledge: acknowledgeMutation.mutate,
        acknowledgeAsync: acknowledgeMutation.mutateAsync,
        isAcknowledging: acknowledgeMutation.isPending,
        markAllRead: markAllReadMutation.mutate,
        isMarkingAllRead: markAllReadMutation.isPending,
    }
}
