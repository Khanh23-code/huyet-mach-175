import { useCallback, useEffect, useRef, useState } from 'react'

/**
 * Quản lý trạng thái mở/đóng mượt (CSS grid transition) cho các bảng group theo đơn yêu cầu.
 */
export function useExpandableRows(collapseDurationMs = 280) {
    const [mountedExpandedKeys, setMountedExpandedKeys] = useState<string[]>([])
    const [openExpandedKeys, setOpenExpandedKeys] = useState<string[]>([])
    const collapseTimersRef = useRef<Record<string, number>>({})

    useEffect(() => {
        const timers = collapseTimersRef.current
        return () => {
            Object.values(timers).forEach((id) => window.clearTimeout(id))
        }
    }, [])

    const toggleRow = useCallback(
        (key: string) => {
            const existingTimer = collapseTimersRef.current[key]
            if (existingTimer) {
                window.clearTimeout(existingTimer)
                delete collapseTimersRef.current[key]
            }

            if (openExpandedKeys.includes(key)) {
                setOpenExpandedKeys((prev) => prev.filter((k) => k !== key))
                collapseTimersRef.current[key] = window.setTimeout(() => {
                    setMountedExpandedKeys((prev) => prev.filter((k) => k !== key))
                    delete collapseTimersRef.current[key]
                }, collapseDurationMs)
            } else {
                setMountedExpandedKeys((prev) => (prev.includes(key) ? prev : [...prev, key]))
                window.requestAnimationFrame(() => {
                    window.requestAnimationFrame(() => {
                        setOpenExpandedKeys((prev) => (prev.includes(key) ? prev : [...prev, key]))
                    })
                })
            }
        },
        [collapseDurationMs, openExpandedKeys],
    )

    return { mountedExpandedKeys, openExpandedKeys, toggleRow }
}
