import type { AboGroup, RhValue } from '../types/medical'

const BLOOD_BY_NUM: Record<number, AboGroup> = { 0: 'A', 1: 'B', 2: 'AB', 3: 'O' }
const VALID_ABO_SET = new Set<string>(['A', 'B', 'AB', 'O'])
const RH_BY_NUM: Record<number, RhValue> = { 0: 'POSITIVE', 1: 'NEGATIVE' }
const RH_BY_STR: Record<string, string> = {
    POSITIVE: '+', POS: '+', '+': '+', 'RH+': '+',
    NEGATIVE: '-', NEG: '-', '-': '-', 'RH-': '-',
}

function formatRhSign(rh: RhValue | number | string): string {
    if (typeof rh === 'number') {
        const mapped = RH_BY_NUM[rh]
        if (mapped === 'POSITIVE') return '+'
        if (mapped === 'NEGATIVE') return '-'
        return '?'
    }
    return RH_BY_STR[String(rh).trim().toUpperCase()] ?? '?'
}

export function formatBloodGroup(
    abo?: AboGroup | number | string | null,
    rh?: RhValue | number | string | null,
): string {
    if (abo === null || abo === undefined || abo === '') return 'Chưa xác định'
    const aboStr = typeof abo === 'number' ? BLOOD_BY_NUM[abo] ?? '?' : String(abo).trim().toUpperCase()
    const sign = rh !== null && rh !== undefined && rh !== '' ? formatRhSign(rh) : ''
    return `${aboStr}${sign}`
}

export const fmtBlood = formatBloodGroup
export const fmtBloodType = formatBloodGroup

export function tryParseBloodGroup(value?: string | null): { bloodType: AboGroup; rhFactor: RhValue } | null {
    if (!value) return null
    const clean = value.trim().toUpperCase()
    if (clean.length < 2) return null

    const aboPart = clean.slice(0, -1)
    const sign = clean.slice(-1)
    if (!VALID_ABO_SET.has(aboPart)) return null

    switch (sign) {
        case '+':
            return { bloodType: aboPart as AboGroup, rhFactor: 'POSITIVE' }
        case '-':
            return { bloodType: aboPart as AboGroup, rhFactor: 'NEGATIVE' }
        default:
            return null
    }
}

export function parseBloodGroup(value: string): { bloodType: AboGroup; rhFactor: RhValue } {
    const parsed = tryParseBloodGroup(value)
    if (!parsed) {
        throw new Error(`Nhóm máu không hợp lệ: "${value}"`)
    }
    return parsed
}
