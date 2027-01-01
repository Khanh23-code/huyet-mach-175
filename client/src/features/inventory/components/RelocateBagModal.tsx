import { useMemo, useState } from 'react'
import { Alert, App, Button, Input, Modal, Select } from 'antd'
import { parseApiError } from '@/services/apiError'
import { useComponentTypes, useStorageLocations } from '../hooks'
import { useRelocateBag } from '../stockHooks'
import { isLocationAtCapacity, isLocationSuitable, storageHint } from '../format'
import { getRequiredZoneForBagStatus, isBagMisplacedZone, statusMeta, storageZoneMeta } from '../stockFormat'
import type { ComponentCode } from '../types'
import type { RelocatableBag } from '../stockTypes'
import { BagStatusTag, BloodGroupTag } from './StockBadges'

interface Props {
    bag: RelocatableBag | null
    onClose: () => void
    onRelocated?: () => void
}

export default function RelocateBagModal({ bag, onClose, onRelocated }: Props) {
    const { message } = App.useApp()
    const { data, isLoading } = useStorageLocations()
    const { data: componentTypes } = useComponentTypes()
    const relocate = useRelocateBag()
    const [target, setTarget] = useState<string>()
    const [note, setNote] = useState('')

    const requiredZone = bag ? getRequiredZoneForBagStatus(bag.status) : null
    const requiredZoneInfo = requiredZone ? storageZoneMeta(requiredZone) : null
    const isMisplaced = bag ? isBagMisplacedZone(bag) : false
    const canRelocateToBackupQuarantine = Boolean(
        bag &&
            bag.status === 'LOCKED' &&
            !bag.isTtiBlocked &&
            bag.blockReasonCode === 'TEMP_EXCURSION',
    )

    const options = useMemo(
        () =>
            (data?.items ?? [])
                .filter((l) => {
                    if (!l.isActive || l.isFull || isLocationAtCapacity(l) || l.locationId === bag?.storageLocationId) return false
                    if (canRelocateToBackupQuarantine) {
                        if (l.zone === 'DISPOSAL_HOLD') return true
                        if (l.zone === 'QUARANTINE') {
                            return isLocationSuitable(bag?.componentTypeCode as ComponentCode, l.targetTemperature, componentTypes)
                        }
                        return false
                    }
                    if (requiredZone && l.zone !== requiredZone) return false
                    if (requiredZone !== 'DISPOSAL_HOLD') {
                        return isLocationSuitable(bag?.componentTypeCode as ComponentCode, l.targetTemperature, componentTypes)
                    }
                    return true
                })
                .map((l) => {
                    const zoneShort = storageZoneMeta(l.zone).shortLabel
                    const cap = l.maxCapacity != null ? ` - ${l.currentBagsCount}/${l.maxCapacity} túi` : ''
                    return {
                        value: l.locationId,
                        label: `${l.refrigeratorName} - ${l.shelfNumber} (${l.targetTemperature}°C - ${zoneShort}${cap})`,
                    }
                }),
        [data, bag, requiredZone, canRelocateToBackupQuarantine, componentTypes],
    )

    const close = () => {
        setTarget(undefined)
        setNote('')
        onClose()
    }

    const submit = async () => {
        if (!bag || target === undefined) return
        try {
            const r = await relocate.mutateAsync({
                bagId: bag.bagId,
                body: { newStorageLocationId: target, note: note.trim() || undefined },
            })
            message.success(r.message || 'Đã đổi vị trí lưu trữ')
            onRelocated?.()
            close()
        } catch (e) {
            message.error(parseApiError(e).message)
        }
    }

    const componentCode = (bag?.componentTypeCode as ComponentCode) || 'WB'
    const tempHint = storageHint(componentCode, componentTypes)

    return (
        <Modal
            open={bag !== null}
            onCancel={close}
            title="Đổi vị trí lưu trữ túi máu"
            width="min(600px, calc(100vw - 32px))"
            destroyOnHidden
            footer={
                <div className="inv-actions" style={{ justifyContent: 'flex-end' }}>
                    <Button onClick={close} disabled={relocate.isPending}>Hủy</Button>
                    <Button type="primary" disabled={target === undefined} loading={relocate.isPending} onClick={submit}>
                        Xác nhận chuyển
                    </Button>
                </div>
            }
        >
            {bag && (
                <div className="stk-form">
                    <dl className="stk-relocate-summary">
                        <div><dt>Barcode</dt><dd className="inv-mono">{bag.barcode}</dd></div>
                        <div><dt>Nhóm máu</dt><dd><BloodGroupTag value={bag.bloodGroup} /></dd></div>
                        <div>
                            <dt>Trạng thái hiện tại</dt>
                            <dd><BagStatusTag status={bag.status} /></dd>
                        </div>
                        <div>
                            <dt>Vị trí hiện tại</dt>
                            <dd>
                                {bag.storageLocationName || '—'}
                                {bag.locationZone ? ` (${storageZoneMeta(bag.locationZone).shortLabel})` : ''}
                            </dd>
                        </div>
                    </dl>

                    {canRelocateToBackupQuarantine ? (
                        <Alert
                            type="info"
                            showIcon
                            title="Túi đang Tạm khóa do sự cố chuỗi lạnh — cho phép chuyển cứu lạnh vào tủ Biệt trữ"
                            description={`Bạn có thể di dời túi sang ngăn tủ Biệt trữ đúng dải nhiệt (${tempHint || 'phù hợp chế phẩm'}) để bảo quản lạnh tạm trong lúc chờ thẩm định, hoặc chuyển sang tủ Cách ly chờ hủy. Trạng thái túi vẫn giữ nguyên là Tạm khóa.`}
                        />
                    ) : requiredZoneInfo ? (
                        <Alert
                            type={isMisplaced ? 'warning' : 'info'}
                            showIcon
                            title={
                                isMisplaced
                                    ? `Túi đang lệch phân vùng — cần chuyển sang "${requiredZoneInfo.label}"`
                                    : `Phân vùng hợp lệ: ${requiredZoneInfo.label}`
                            }
                            description={
                                requiredZone === 'DISPOSAL_HOLD'
                                    ? `Túi ở trạng thái "${statusMeta(bag.status).label}" chỉ được điều chuyển vào ngăn tủ thuộc phân vùng ${requiredZoneInfo.label}.`
                                    : `Túi ở trạng thái "${statusMeta(bag.status).label}" chỉ được chuyển sang ngăn tủ thuộc phân vùng ${requiredZoneInfo.label}${tempHint ? ` với nhiệt độ phù hợp (${tempHint})` : ''}.`
                            }
                        />
                    ) : null}

                    <div className="stk-field">
                        <label>Vị trí mới <span className="stk-req">*</span></label>
                        <Select
                            className="stk-relocate-select"
                            style={{ width: '100%' }}
                            showSearch
                            loading={isLoading}
                            placeholder={
                                requiredZoneInfo
                                    ? `Chọn ngăn tủ thuộc ${requiredZoneInfo.label}`
                                    : 'Chọn tủ / ngăn còn chỗ'
                            }
                            options={options}
                            value={target}
                            onChange={setTarget}
                            optionFilterProp="label"
                            optionRender={(option) => (
                                <div style={{ whiteSpace: 'normal', lineHeight: 1.45, paddingBlock: 2 }}>
                                    {option.label}
                                </div>
                            )}
                            notFoundContent={
                                requiredZoneInfo
                                    ? `Không còn ngăn tủ phù hợp thuộc phân vùng ${requiredZoneInfo.label}`
                                    : 'Không còn vị trí khả dụng'
                            }
                        />
                    </div>
                    <div className="stk-field">
                        <label>Lý do / ghi chú</label>
                        <Input.TextArea rows={3} maxLength={255} showCount value={note} onChange={(e) => setNote(e.target.value)} />
                    </div>
                    <Alert type="info" showIcon title="Lịch sử di chuyển được ghi vào nhật ký hệ thống." />
                </div>
            )}
        </Modal>
    )
}