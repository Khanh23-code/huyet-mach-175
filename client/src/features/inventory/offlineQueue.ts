import { useSyncExternalStore } from 'react'
import { useAuthStore } from '@/features/auth/authStore'
import type { OfflineTransition, TransitionRequest } from './stockTypes'

/** Hàng đợi lệnh chuyển trạng thái khi mất mạng (phân vùng theo userId, TTL 2 giờ, khóa đa tab). */
const LEGACY_KEY = 'inventory.offlineTransitions.v1'
const KEY_PREFIX = 'inventory.offlineTransitions.v1:'
const LOCK_PREFIX = 'inventory.offlineSyncLock.v1:'
export const OFFLINE_TTL_MS = 2 * 60 * 60 * 1000 // 2 giờ
const SYNC_LOCK_TTL_MS = 30_000 // 30 giây

const TAB_ID = `tab-${Date.now()}-${Math.random().toString(36).slice(2, 8)}`
const listeners = new Set<() => void>()

const getActiveUserId = (): string | null => useAuthStore.getState().user?.userId ?? null
const keyForUser = (userId: string) => `${KEY_PREFIX}${userId}`
const lockKeyForUser = (userId: string) => `${LOCK_PREFIX}${userId}`

const readForUser = (userId: string | null): OfflineTransition[] => {
    if (!userId) return []
    try {
        const raw = JSON.parse(localStorage.getItem(keyForUser(userId)) ?? '[]')
        return Array.isArray(raw) ? raw : []
    } catch {
        return []
    }
}

let activeUserId: string | null = getActiveUserId()
let snapshot: OfflineTransition[] = readForUser(activeUserId)

const emit = () => listeners.forEach((l) => l())

const refreshForCurrentUser = () => {
    const nextUserId = getActiveUserId()
    activeUserId = nextUserId
    snapshot = readForUser(nextUserId)
    emit()
}

const write = (items: OfflineTransition[]) => {
    const userId = getActiveUserId()
    activeUserId = userId
    if (!userId) {
        snapshot = []
        emit()
        return
    }
    snapshot = items
    try {
        localStorage.setItem(keyForUser(userId), JSON.stringify(items))
    } catch {
        /* storage đầy / bị chặn: vẫn giữ trong bộ nhớ */
    }
    emit()
}

if (typeof window !== 'undefined') {
    // Dọn key legacy chưa phân vùng userId để tránh rò rỉ lệnh từ ca trực cũ.
    try {
        localStorage.removeItem(LEGACY_KEY)
    } catch {
        /* ignore */
    }

    useAuthStore.subscribe((state) => {
        const nextUserId = state.user?.userId ?? null
        if (nextUserId !== activeUserId) {
            if (activeUserId && !nextUserId) {
                // Người dùng vừa đăng xuất -> dọn sạch hàng đợi & khóa của tài khoản đó.
                try {
                    localStorage.removeItem(keyForUser(activeUserId))
                    localStorage.removeItem(lockKeyForUser(activeUserId))
                } catch {
                    /* ignore */
                }
            }
            refreshForCurrentUser()
        }
    })

    window.addEventListener('storage', (e) => {
        const userId = getActiveUserId()
        if (userId && e.key === keyForUser(userId)) {
            snapshot = readForUser(userId)
            emit()
        }
    })
}

export const isOfflineExpired = (item: OfflineTransition, nowMs = Date.now()): boolean => {
    if (!item.expiresAt) return false
    return new Date(item.expiresAt).getTime() <= nowMs
}

const generateIdempotencyKey = (): string => {
    if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
        return crypto.randomUUID()
    }
    return `idem-${Date.now()}-${Math.random().toString(36).slice(2, 10)}`
}

/**
 * Thêm lệnh vào hàng đợi ngoại tuyến của user hiện tại.
 * - Chặn đưa lệnh chuyển sang AVAILABLE khi chưa có expectedCurrentStatus (tránh mở khóa mù).
 * - Chống trùng theo barcode (ghi đè lệnh cũ của cùng barcode).
 */
export const addOffline = (req: TransitionRequest): 'added' | 'replaced' | 'blocked' => {
    if (!getActiveUserId()) return 'blocked'
    if (req.targetStatus === 'AVAILABLE' && !req.expectedCurrentStatus) {
        return 'blocked'
    }

    const now = Date.now()
    const normalizedBarcode = req.barcode.trim().toLowerCase()
    const existingIndex = snapshot.findIndex(
        (i) => i.barcode.trim().toLowerCase() === normalizedBarcode,
    )

    const idempotencyKey = req.idempotencyKey || generateIdempotencyKey()
    const nextItem: OfflineTransition = {
        ...req,
        barcode: req.barcode.trim(),
        id: `${now}-${Math.random().toString(36).slice(2, 7)}`,
        idempotencyKey,
        createdAt: new Date(now).toISOString(),
        expiresAt: new Date(now + OFFLINE_TTL_MS).toISOString(),
    }

    if (existingIndex >= 0) {
        const updated = [...snapshot]
        updated[existingIndex] = nextItem
        write(updated)
        return 'replaced'
    }

    write([...snapshot, nextItem])
    return 'added'
}

export const removeOffline = (id: string) => write(snapshot.filter((i) => i.id !== id))

export const removeExpiredOffline = () => {
    const now = Date.now()
    write(snapshot.filter((i) => !isOfflineExpired(i, now)))
}

export const markOfflineError = (id: string, error?: string) =>
    write(snapshot.map((i) => (i.id === id ? { ...i, error } : i)))

/** Dọn sạch hàng đợi ngoại tuyến của user hiện tại khi đăng xuất. */
export const clearCurrentUserOfflineQueue = () => {
    const userId = getActiveUserId()
    if (userId) {
        try {
            localStorage.removeItem(keyForUser(userId))
            localStorage.removeItem(lockKeyForUser(userId))
        } catch {
            /* ignore */
        }
    }
    snapshot = []
    emit()
}

/** Khóa mutex đa tab chống gửi đồng thời cùng 1 hàng đợi ngoại tuyến. */
export const acquireOfflineSyncLock = (): boolean => {
    const userId = getActiveUserId()
    if (!userId) return false
    const lockKey = lockKeyForUser(userId)
    const now = Date.now()

    try {
        const raw = localStorage.getItem(lockKey)
        if (raw) {
            const parsed = JSON.parse(raw) as { tabId?: string; expiresAt?: number }
            if (parsed.tabId && parsed.tabId !== TAB_ID && (parsed.expiresAt ?? 0) > now) {
                return false
            }
        }
        localStorage.setItem(lockKey, JSON.stringify({ tabId: TAB_ID, expiresAt: now + SYNC_LOCK_TTL_MS }))
        return true
    } catch {
        return true
    }
}

export const releaseOfflineSyncLock = () => {
    const userId = getActiveUserId()
    if (!userId) return
    const lockKey = lockKeyForUser(userId)
    try {
        const raw = localStorage.getItem(lockKey)
        if (raw) {
            const parsed = JSON.parse(raw) as { tabId?: string }
            if (parsed.tabId === TAB_ID) {
                localStorage.removeItem(lockKey)
            }
        }
    } catch {
        /* ignore */
    }
}

export const toRequest = ({
    barcode,
    targetStatus,
    storageLocationId,
    notes,
    expectedCurrentStatus,
    expectedRowVersion,
    idempotencyKey,
}: OfflineTransition): TransitionRequest => ({
    barcode,
    targetStatus,
    storageLocationId,
    notes,
    expectedCurrentStatus,
    expectedRowVersion,
    idempotencyKey,
})

export const useOfflineQueue = () =>
    useSyncExternalStore(
        (cb) => {
            listeners.add(cb)
            return () => listeners.delete(cb)
        },
        () => snapshot,
    )
