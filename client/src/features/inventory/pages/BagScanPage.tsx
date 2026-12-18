import { useCallback, useEffect, useMemo, useState, useSyncExternalStore } from 'react'
import { Alert, App, Badge, Button, Input, Select, Tabs } from 'antd'
import { BarcodeOutlined, CameraOutlined, SearchOutlined } from '@ant-design/icons'
import { usePermission } from '@/features/auth/usePermission'
import { PERMISSIONS } from '@/config/permissions'
import { parseApiError } from '@/services/apiError'
import { PageContainer, PageHeader, SectionCard, StatusPill } from '@/shared/components'
import { stockApi } from '../stockApi'
import { useComponentTypes, useStorageLocations } from '../hooks'
import { useOfflineSync } from '../stockHooks'
import { addOffline } from '../offlineQueue'
import { locationOptions } from '../format'
import { getRequiredZoneForBagStatus, statusMeta } from '../stockFormat'
import { isNetworkError } from '@/shared/utils/network'
import type { BagScan, BagStatus } from '../stockTypes'
import CameraScanner from '../components/CameraScanner'
import BagScanResult from '../components/BagScanResult'
import RecentLogsPanel from '../components/RecentLogsPanel'
import OfflineQueuePanel from '../components/OfflineQueuePanel'
import './InventoryPages.css'
import './Disposal.css'
import './Stock.css'
import './BagScan.css'

const useOnline = () =>
    useSyncExternalStore(
        (cb) => {
            window.addEventListener('online', cb)
            window.addEventListener('offline', cb)
            return () => {
                window.removeEventListener('online', cb)
                window.removeEventListener('offline', cb)
            }
        },
        () => navigator.onLine,
    )

export default function BagScanPage() {
    const { message } = App.useApp()
    const { can } = usePermission()
    const canEdit = can(PERMISSIONS.INVENTORY_EDIT)
    const online = useOnline()

    const [code, setCode] = useState('')
    const [looking, setLooking] = useState(false)
    const [result, setResult] = useState<BagScan | null>(null)
    const [cameraOn, setCameraOn] = useState(false)
    const [tab, setTab] = useState('logs')
    // Quét thất bại do mất mạng -> chỉ cho ghi nhận trạng thái an toàn (chặn chuyển mù sang AVAILABLE)
    const [offlineCode, setOfflineCode] = useState<string | null>(null)
    const [offlineTarget, setOfflineTarget] = useState<BagStatus>('READY_TESTING')
    const [offlineLocationId, setOfflineLocationId] = useState<string | undefined>(undefined)

    const { data: cachedLocations } = useStorageLocations()
    const { data: componentTypes } = useComponentTypes()
    const sync = useOfflineSync()

    const offlineLocationOptions = useMemo(() => {
        const requiredZone = getRequiredZoneForBagStatus(offlineTarget)
        return locationOptions(cachedLocations?.items ?? [], 'WB', requiredZone ?? undefined, componentTypes)
    }, [cachedLocations, offlineTarget, componentTypes])

    // Tắt auto-sync mù khi có mạng lại: chỉ nhắc KTV kiểm tra & xác nhận gửi từng lệnh.
    useEffect(() => {
        if (!canEdit) return
        const onUp = () => {
            if (sync.items.length > 0) {
                message.info(`Đã khôi phục kết nối mạng. Bạn có ${sync.items.length} lệnh ngoại tuyến đang chờ xác nhận gửi lại.`)
                setTab('offline')
            }
        }
        window.addEventListener('online', onUp)
        return () => window.removeEventListener('online', onUp)
    }, [canEdit, sync.items.length, message])

    const lookup = useCallback(async (raw: string) => {
        const barcode = raw.trim()
        if (!barcode) return
        setLooking(true)
        setOfflineCode(null)
        try {
            setResult(await stockApi.scan(barcode))
            setCode('')
        } catch (e) {
            setResult(null)
            if (isNetworkError(e)) {
                setOfflineCode(barcode)
                message.warning('Không kết nối được máy chủ.')
            } else {
                message.error(parseApiError(e).message)
            }
        } finally {
            setLooking(false)
        }
    }, [message])

    const enqueueOffline = () => {
        if (!offlineCode) return
        const status = addOffline({
            barcode: offlineCode,
            targetStatus: offlineTarget,
            storageLocationId: offlineLocationId,
        })
        if (status === 'blocked') {
            message.error('Không được phép đưa lệnh chuyển sang Sẵn sàng (AVAILABLE) vào hàng đợi khi chưa kiểm tra trạng thái gốc.')
            return
        }
        message.success(
            status === 'replaced'
                ? `Đã cập nhật lệnh ngoại tuyến cho "${offlineCode}"`
                : `Đã ghi nhận "${offlineCode}" vào hàng đợi ngoại tuyến`,
        )
        setOfflineCode(null)
        setOfflineLocationId(undefined)
        setTab('offline')
    }

    return (
        <PageContainer>
            <PageHeader
                breadcrumb={[{ title: 'Túi máu & Kho' }, { title: 'Quét vòng đời' }]}
                title="Quét cập nhật trạng thái túi máu"
                subtitle="Quét định danh để truy xuất và cập nhật trạng thái túi máu theo thời gian thực."
                extra={
                    <StatusPill tone={online ? 'primary' : 'warning'} pulse={online}>
                        {online ? 'Máy quét đang hoạt động' : 'Mất kết nối - chế độ ngoại tuyến'}
                    </StatusPill>
                }
            />

            <SectionCard bodyClassName="scan-card">
                <div className="scan-stage">
                    {cameraOn ? (
                        <CameraScanner
                            active={cameraOn}
                            onDetected={(c) => { setCode(c); lookup(c) }}
                            onError={(m) => { message.error(m); setCameraOn(false) }}
                        />
                    ) : (
                        <div className="scan-idle">
                            <span className="scan-corner tl" /><span className="scan-corner tr" />
                            <span className="scan-corner bl" /><span className="scan-corner br" />
                            <BarcodeOutlined className="scan-idle__icon" />
                            <b>Đưa mã Barcode / QR vào khung</b>
                            <small>Dùng máy quét USB (tự nhập vào ô bên dưới) hoặc bật camera</small>
                        </div>
                    )}
                    <span className="scan-live"><i className={cameraOn ? 'on' : ''} /> {cameraOn ? 'CAMERA LIVE' : 'CAMERA TẮT'}</span>
                    <Button className="scan-cam-btn" icon={<CameraOutlined />} onClick={() => setCameraOn((v) => !v)}>
                        {cameraOn ? 'Tắt camera' : 'Bật camera'}
                    </Button>
                </div>

                <div className="scan-manual">
                    <small>Hoặc nhập mã định danh thủ công</small>
                    <div className="scan-manual__row">
                        <Input
                            size="large" autoFocus autoComplete="off" allowClear
                            prefix={<SearchOutlined />} placeholder="Ví dụ: TM-250602-0184"
                            value={code} disabled={looking}
                            onChange={(e) => setCode(e.target.value)}
                            onPressEnter={() => lookup(code)}
                        />
                        <Button type="primary" size="large" loading={looking} disabled={!code.trim()} onClick={() => lookup(code)}>
                            Tra cứu túi máu
                        </Button>
                    </div>
                </div>
            </SectionCard>

            {offlineCode && (
                <Alert
                    type="warning" showIcon
                    title={`Mất kết nối khi tra cứu "${offlineCode}"`}
                    description={
                        canEdit ? (
                            <div className="scan-offline">
                                <span>Ghi nhận lệnh an toàn (không hỗ trợ chuyển mù sang Sẵn sàng):</span>
                                <Select
                                    style={{ width: 190 }}
                                    value={offlineTarget}
                                    onChange={(v) => {
                                        setOfflineTarget(v)
                                        setOfflineLocationId(undefined)
                                    }}
                                    options={(['READY_TESTING', 'LOCKED'] as BagStatus[]).map((s) => ({
                                        value: s,
                                        label: statusMeta(s).label,
                                    }))}
                                />
                                <Select
                                    style={{ width: 280 }}
                                    allowClear
                                    placeholder="Chọn tủ lưu trữ từ cache (tùy chọn)"
                                    value={offlineLocationId}
                                    onChange={setOfflineLocationId}
                                    options={offlineLocationOptions}
                                />
                                <Button type="primary" onClick={enqueueOffline}>Thêm vào hàng đợi</Button>
                            </div>
                        ) : 'Hãy thử lại khi có kết nối.'
                    }
                />
            )}

            {result && (
                <BagScanResult
                    key={`${result.barcode}-${result.currentStatus}`}
                    bag={result}
                    onChanged={lookup}
                    onQueued={() => { setResult(null); setTab('offline') }}
                />
            )}

            <SectionCard>
                <Tabs
                    activeKey={tab}
                    onChange={setTab}
                    items={[
                        { key: 'logs', label: 'Nhật ký gần đây', children: <RecentLogsPanel /> },
                        {
                            key: 'offline',
                            label: <Badge count={sync.items.length} size="small" offset={[8, -2]}>Hàng đợi ngoại tuyến</Badge>,
                            children: <OfflineQueuePanel sync={sync} canEdit={canEdit} />,
                        },
                    ]}
                />
            </SectionCard>
        </PageContainer>
    )
}