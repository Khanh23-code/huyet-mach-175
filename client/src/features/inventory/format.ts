import type { BloodBagLite, ChildCode, ComponentCode, ComponentTypeOption, StorageLocation } from './types'

export const CHILD_CODES: ChildCode[] = ['PRBC', 'FFP', 'PLT']

export const COMPONENT_LABEL: Record<ComponentCode, string> = {
    WB: 'Máu toàn phần',
    PRBC: 'Khối hồng cầu',
    FFP: 'Huyết tương tươi đông lạnh',
    PLT: 'Khối tiểu cầu',
}

type TempRangeConfig = Pick<ComponentTypeOption, 'typeCode' | 'minTemp' | 'maxTemp' | 'storageTemperature'>

const findTempConfig = (code: ComponentCode, configs?: TempRangeConfig[]) =>
    configs?.find(
        (c) =>
            c.typeCode.toUpperCase() === code &&
            c.minTemp != null &&
            c.maxTemp != null &&
            c.minTemp <= c.maxTemp &&
            (c.minTemp !== 0 || c.maxTemp !== 0),
    )

export const isLocationSuitable = (
    code: ComponentCode,
    temp: number,
    configs?: TempRangeConfig[],
) => {
    const cfg = findTempConfig(code, configs)
    if (cfg && cfg.minTemp != null && cfg.maxTemp != null) {
        return temp >= cfg.minTemp && temp <= cfg.maxTemp
    }
    switch (code) {
        case 'WB':
        case 'PRBC':
            return temp >= 2 && temp <= 6
        case 'FFP':
            return temp <= -25
        case 'PLT':
            return temp >= 20 && temp <= 24
    }
}

export const storageHint = (code: ComponentCode, configs?: TempRangeConfig[]) => {
    const cfg = findTempConfig(code, configs)
    if (cfg && cfg.minTemp != null && cfg.maxTemp != null) {
        return `${cfg.minTemp}°C đến ${cfg.maxTemp}°C`
    }
    return ({ WB: '2°C đến 6°C', PRBC: '2°C đến 6°C', FFP: '-25°C hoặc thấp hơn', PLT: '20°C đến 24°C' })[code]
}

const ZONE_SHORT_LABEL: Record<StorageLocation['zone'], string> = {
    QUARANTINE: 'Biệt trữ',
    RELEASED: 'Kho an toàn',
    DISPOSAL_HOLD: 'Chờ hủy',
}

export const isLocationAtCapacity = (l: StorageLocation) =>
    l.maxCapacity != null && l.currentBagsCount >= l.maxCapacity

export const locationOptions = (
    locations: StorageLocation[],
    code: ComponentCode,
    requiredZone?: StorageLocation['zone'],
    configs?: TempRangeConfig[],
) =>
    locations
        .filter(
            (l) =>
                l.isActive &&
                !l.isFull &&
                !isLocationAtCapacity(l) &&
                (requiredZone ? l.zone === requiredZone : l.zone !== 'DISPOSAL_HOLD') &&
                (requiredZone === 'DISPOSAL_HOLD' || isLocationSuitable(code, l.targetTemperature, configs)),
        )
        .map((l) => {
            const cap = l.maxCapacity != null ? ` - ${l.currentBagsCount}/${l.maxCapacity} túi` : ''
            return {
                value: l.locationId,
                label: `${l.refrigeratorName} - ${l.shelfNumber} (${l.targetTemperature}°C - ${ZONE_SHORT_LABEL[l.zone] ?? l.zone}${cap})`,
            }
        })

export { BLOOD_GROUP_OPTIONS, EXTERNAL_VOLUME_OPTIONS } from '@/shared/constants/medical'

export const splitBloodGroup = (value: string) => ({
    bloodType: value.slice(0, -1) as 'A' | 'B' | 'AB' | 'O',
    rhFactor: (value.endsWith('+') ? 'POSITIVE' : 'NEGATIVE') as 'POSITIVE' | 'NEGATIVE',
})

export const childBarcode = (parentBarcode: string, code: ChildCode) => `${parentBarcode}-${code}`
export { addDaysUtcIso, addDaysUtcIso as addDaysIso } from '@/shared/formatters/date'

export const explainNotSeparable = (bag: BloodBagLite | undefined, code: string) => {
    if (!bag) return `Không tìm thấy túi máu với mã '${code}'.`
    if (bag.componentTypeCode !== 'WB') return `Túi '${bag.barcode}' không phải máu toàn phần, không thể điều chế.`
    if (bag.status === 'PROCESSED') return `Túi '${bag.barcode}' đã được điều chế trước đó.`
    return `Túi '${bag.barcode}' hiện chưa đạt điều kiện điều chế. Chỉ túi đã xét nghiệm đạt chuẩn mới được điều chế.`
}