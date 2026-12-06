import { useEffect, useState } from 'react'

/**
 * Đệm số bằng '0' phía trước
 */
export const pad = (n: number | string, len = 2): string => String(n).padStart(len, '0')

/**
 * Lấy ngày hiện tại dạng ISO 'YYYY-MM-DD' cố định theo múi giờ Việt Nam ('Asia/Ho_Chi_Minh' / UTC+7).
 * Giải quyết triệt để lỗi sai lệch 1 ngày khi dùng toISOString() vào khung giờ 00:00 - 06:59 sáng.
 */
export const getTodayIso = (): string => {
    try {
        const formatter = new Intl.DateTimeFormat('en-CA', {
            timeZone: 'Asia/Ho_Chi_Minh',
            year: 'numeric',
            month: '2-digit',
            day: '2-digit',
        })
        return formatter.format(new Date()) // Format 'en-CA' luôn là YYYY-MM-DD
    } catch {
        const d = new Date()
        return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`
    }
}

/**
 * Alias cho getTodayIso: lấy ngày hiện tại định dạng 'YYYY-MM-DD' theo múi giờ Việt Nam.
 */
export const todayIso = getTodayIso

function msUntilVnMidnight(): number {
    try {
        const parts = new Intl.DateTimeFormat('en-GB', {
            timeZone: 'Asia/Ho_Chi_Minh',
            hour: '2-digit',
            minute: '2-digit',
            second: '2-digit',
            hour12: false,
        }).formatToParts(new Date())
        const get = (type: string) => Number(parts.find((p) => p.type === type)?.value ?? 0)
        const elapsedSec = (get('hour') % 24) * 3600 + get('minute') * 60 + get('second')
        return Math.max(1000, (86400 - elapsedSec) * 1000 + 1000)
    } catch {
        const now = new Date()
        const next = new Date(now.getFullYear(), now.getMonth(), now.getDate() + 1, 0, 0, 1)
        return Math.max(1000, next.getTime() - now.getTime())
    }
}

/**
 * Hook trả về ngày hiện tại theo giờ Việt Nam và tự cập nhật khi qua nửa đêm hoặc khi tab lấy lại focus.
 */
export function useTodayIso(): string {
    const [today, setToday] = useState<string>(getTodayIso)

    useEffect(() => {
        let timerId: number | undefined

        const syncAndSchedule = () => {
            const current = getTodayIso()
            setToday((prev) => (prev === current ? prev : current))
            window.clearTimeout(timerId)
            timerId = window.setTimeout(syncAndSchedule, msUntilVnMidnight())
        }

        const onVisible = () => {
            if (document.visibilityState === 'visible') syncAndSchedule()
        }

        syncAndSchedule()
        window.addEventListener('focus', syncAndSchedule)
        document.addEventListener('visibilitychange', onVisible)

        return () => {
            window.clearTimeout(timerId)
            window.removeEventListener('focus', syncAndSchedule)
            document.removeEventListener('visibilitychange', onVisible)
        }
    }, [])

    return today
}

