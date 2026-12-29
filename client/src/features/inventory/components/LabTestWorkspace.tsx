import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { Alert, Button, Checkbox, Input, InputNumber, Popconfirm, Radio, Select, message } from 'antd'
import { CheckCircleOutlined, CloseCircleOutlined, SwapOutlined, WarningOutlined } from '@ant-design/icons'
import Can from '@/features/auth/components/Can'
import { PERMISSIONS } from '@/config/permissions'
import { parseApiError } from '@/services/apiError'
import { fmtDateTime } from '@/shared/formatters/date'
import { BloodGroupTag, SectionCard } from '@/shared/components'
import { useRecordLabTest } from '../labTestsHooks'
import {
    ABO_OPTIONS,
    INDICATORS,
    RESULT_OPTIONS,
    RH_OPTIONS,
    WEAK_D_OPTIONS,
    formatGroup,
} from '../labTestsFormat'
import { storageZoneMeta } from '../stockFormat'
import type { RelocatableBag } from '../stockTypes'
import BagOriginPanel from './BagOriginPanel'
import RelocateBagModal from './RelocateBagModal'
import type {
    AboType,
    IndicatorKey,
    LabQueueItem,
    LabTestResult,
    RhValue,
    TestResultValue,
} from '../labTestsTypes'

interface Props {
    item: LabQueueItem
    canEdit: boolean
    canDispose: boolean
    onDone: () => void
}

type Draft = Record<IndicatorKey, TestResultValue | null>

const EMPTY_DRAFT: Draft = {
    hivResult: null,
    hbvResult: null,
    hcvResult: null,
    syphilisResult: null,
    malariaResult: null,
    irregularAntibody: null,
    natHiv: null,
    natHbv: null,
    natHcv: null,
}

const ALL_NEGATIVE_DRAFT: Draft = {
    hivResult: 'NEGATIVE',
    hbvResult: 'NEGATIVE',
    hcvResult: 'NEGATIVE',
    syphilisResult: 'NEGATIVE',
    malariaResult: 'NEGATIVE',
    irregularAntibody: 'NEGATIVE',
    natHiv: 'NEGATIVE',
    natHbv: 'NEGATIVE',
    natHcv: 'NEGATIVE',
}

export default function LabTestWorkspace({ item, canEdit, canDispose, onDone }: Props) {
    const navigate = useNavigate()
    const record = useRecordLabTest()

    const [draft, setDraft] = useState<Draft>(EMPTY_DRAFT)
    const [aboForward, setAboForward] = useState<AboType | null>(null)
    const [aboReverse, setAboReverse] = useState<AboType | null>(null)
    const [rh, setRh] = useState<RhValue | null>(null)
    const [weakD, setWeakD] = useState<TestResultValue | null>(null)
    const [iqcPassed, setIqcPassed] = useState(true)
    const [scoValue, setScoValue] = useState<number | null>(null)
    const [serumSampleLocation, setSerumSampleLocation] = useState('')
    const [notes, setNotes] = useState('')
    const [result, setResult] = useState<LabTestResult | null>(null)
    const [relocating, setRelocating] = useState<RelocatableBag | null>(null)
    const [relocatedToHold, setRelocatedToHold] = useState(false)

    const serologyList = INDICATORS.filter((i) => i.group === 'SEROLOGY' || i.group === 'ANTIBODY')
    const natList = INDICATORS.filter((i) => i.group === 'NAT')

    const allFilled = INDICATORS.every((i) => draft[i.key] !== null)
    const positives = INDICATORS.filter((i) => draft[i.key] === 'POSITIVE')
    const grayzones = INDICATORS.filter((i) => draft[i.key] === 'GRAYZONE')

    const aboMismatch = aboForward !== null && aboReverse !== null && aboForward !== aboReverse
    const needsWeakD = rh === 'NEGATIVE'
    const weakDMissing = needsWeakD && weakD === null
    const weakDGrayzone = needsWeakD && weakD === 'GRAYZONE'

    const effectiveRh: RhValue | null =
        rh === 'NEGATIVE' && weakD === 'POSITIVE' ? 'POSITIVE' : rh
    const groupReady = aboForward !== null && aboReverse !== null && !aboMismatch && effectiveRh !== null && !weakDMissing
    const confirmedGroup = groupReady && aboForward && effectiveRh ? formatGroup(aboForward, effectiveRh) : null

    const donorConfirmedMismatch = Boolean(
        confirmedGroup &&
            item.isDonorLabConfirmedBloodGroup &&
            item.donorConfirmedBloodGroup &&
            confirmedGroup !== item.donorConfirmedBloodGroup,
    )
    const expectedMismatch = Boolean(
        confirmedGroup && !donorConfirmedMismatch && confirmedGroup !== item.expectedBloodGroup,
    )

    const verdict: 'PASSED' | 'FAILED' | 'INCONCLUSIVE' | null = !allFilled
        ? null
        : positives.length > 0
          ? 'FAILED'
          : grayzones.length > 0 || weakDGrayzone
            ? 'INCONCLUSIVE'
            : 'PASSED'

    const canSubmit = canEdit && !item.isExpired && iqcPassed && verdict !== null && groupReady

    const submit = async () => {
        if (!canSubmit || !aboForward || !aboReverse || !rh) return
        try {
            const r = await record.mutateAsync({
                barcode: item.barcode,
                hivResult: draft.hivResult as TestResultValue,
                hbvResult: draft.hbvResult as TestResultValue,
                hcvResult: draft.hcvResult as TestResultValue,
                syphilisResult: draft.syphilisResult as TestResultValue,
                malariaResult: draft.malariaResult as TestResultValue,
                irregularAntibody: draft.irregularAntibody as TestResultValue,
                natHiv: draft.natHiv as TestResultValue,
                natHbv: draft.natHbv as TestResultValue,
                natHcv: draft.natHcv as TestResultValue,
                scoValue: scoValue ?? undefined,
                iqcPassed,
                aboForward,
                aboReverse,
                weakDResult: needsWeakD ? weakD : undefined,
                confirmedBloodType: aboForward,
                confirmedRhFactor: rh,
                serumSampleLocation: serumSampleLocation.trim() || undefined,
                notes: notes.trim() || undefined,
            })
            setResult(r)
        } catch (e) {
            message.error(parseApiError(e).message)
        }
    }

    if (result) {
        const failed = result.overallConclusion === 'FAILED'
        const locked = result.newBagStatus === 'LOCKED'
        const needsZoneRelocation =
            !relocatedToHold &&
            (result.requiresZoneRelocation ?? (locked && result.locationZone !== 'DISPOSAL_HOLD'))

        const openRelocate = () => {
            setRelocating({
                bagId: result.bagId,
                barcode: result.barcode,
                bloodGroup: result.confirmedBloodGroup || item.expectedBloodGroup,
                componentTypeCode: item.componentTypeCode,
                storageLocationId: item.storageLocationId ?? null,
                storageLocationName: item.storageLocationName ?? null,
                status: result.newBagStatus,
                locationZone: result.locationZone ?? null,
                requiresZoneRelocation: needsZoneRelocation,
            })
        }

        return (
            <SectionCard
                title={
                    <>
                        {locked ? (
                            <CloseCircleOutlined style={{ color: 'var(--c-danger)' }} />
                        ) : (
                            <CheckCircleOutlined style={{ color: 'var(--c-primary)' }} />
                        )}{' '}
                        {failed
                            ? 'Túi máu không đạt chuẩn an toàn'
                            : result.hasBloodGroupDiscrepancy
                              ? 'Túi máu bị khóa do bất đồng nhóm máu'
                              : result.overallConclusion === 'INCONCLUSIVE'
                                ? 'Kết quả vùng xám - Chờ kiểm tra lại'
                                : 'Đã ghi nhận kết quả - Chờ Trưởng khoa phê duyệt'}
                    </>
                }
                subtitle={`Túi ${result.barcode} - Nhóm máu định được ${result.confirmedBloodGroup} - KTV ${result.technicianName} - ${fmtDateTime(result.testedAt)}`}
                bodyClassName="inv-result"
            >
                <Alert
                    type={locked ? 'error' : 'success'}
                    showIcon
                    title={result.message}
                    description={locked ? result.discardReason : 'Trưởng khoa / KTV trưởng sẽ phê duyệt tại tab "Chờ Trưởng khoa phê duyệt" để chuyển túi sang Đạt xét nghiệm.'}
                />

                {needsZoneRelocation && (
                    <Alert
                        type="warning"
                        showIcon
                        icon={<WarningOutlined />}
                        title="Cần điều chuyển vật lý sang tủ Cách ly chờ hủy"
                        description={
                            <span>
                                Túi máu đã bị tạm khóa nhưng hiện vẫn đang nằm tại phân khu{' '}
                                <b>{storageZoneMeta(result.locationZone ?? 'QUARANTINE').label}</b>
                                {item.storageLocationName ? ` (${item.storageLocationName})` : ''}. Vui lòng chuyển túi sang tủ{' '}
                                <b>{storageZoneMeta('DISPOSAL_HOLD').label}</b> để tránh nhầm lẫn.
                            </span>
                        }
                    />
                )}

                {relocatedToHold && (
                    <Alert
                        type="success"
                        showIcon
                        title="Đã điều chuyển túi máu sang phân khu Cách ly chờ hủy."
                    />
                )}

                <div className="inv-actions">
                    {needsZoneRelocation && (
                        <Can do={PERMISSIONS.INVENTORY_EDIT}>
                            <Button type="primary" icon={<SwapOutlined />} onClick={openRelocate}>
                                Chuyển sang tủ Chờ hủy
                            </Button>
                        </Can>
                    )}
                    {failed && canDispose && (
                        <Button
                            type="primary"
                            danger
                            onClick={() => navigate(`/inventory/disposals?barcode=${encodeURIComponent(result.barcode)}`)}
                        >
                            Lập biên bản hủy túi này
                        </Button>
                    )}
                    <Button onClick={onDone}>Xét nghiệm túi khác</Button>
                </div>

                <RelocateBagModal
                    bag={relocating}
                    onClose={() => setRelocating(null)}
                    onRelocated={() => setRelocatedToHold(true)}
                />
            </SectionCard>
        )
    }

    return (
        <SectionCard
            title={`Nhập kết quả xét nghiệm túi ${item.barcode}`}
            subtitle="Bắt buộc đủ 5 tác nhân huyết thanh, sàng lọc kháng thể bất thường, 3 chỉ số NAT và định nhóm ABO 2 phương pháp."
            extra={
                canEdit && !item.isExpired ? (
                    <Button size="small" onClick={() => setDraft(ALL_NEGATIVE_DRAFT)}>
                        Đặt toàn bộ Âm tính
                    </Button>
                ) : null
            }
        >
            <BagOriginPanel
                source={item.source}
                bagBloodGroup={item.expectedBloodGroup}
                collectedAt={item.collectedAt}
                expiredAt={item.expiredAt}
                isExpired={item.isExpired}
            />

            <dl className="inv-parent">
                <div>
                    <dt>Nhóm máu dự kiến</dt>
                    <dd>
                        <BloodGroupTag value={item.expectedBloodGroup} size="sm" />
                        {item.isDonorLabConfirmedBloodGroup && item.donorConfirmedBloodGroup && (
                            <div style={{ fontSize: 11, color: 'var(--c-text-muted)', marginTop: 2 }}>
                                Đã khẳng định trước đó: <b>{item.donorConfirmedBloodGroup}</b>
                            </div>
                        )}
                    </dd>
                </div>
                <div><dt>Chế phẩm</dt><dd>{item.componentTypeName}</dd></div>
                <div><dt>Thể tích</dt><dd>{item.volumeMl} ml</dd></div>
                <div><dt>Vị trí</dt><dd>{item.storageLocationName ?? '—'}</dd></div>
            </dl>

            <div className="lab-section">
                <div className="lab-section__head">
                    <h3>1. Sàng lọc 5 tác nhân truyền nhiễm &amp; Kháng thể bất thường</h3>
                </div>
                {serologyList.map((ind) => (
                    <div
                        key={ind.key}
                        className={`lab-row${draft[ind.key] === 'POSITIVE' ? ' is-pos' : ''}`}
                    >
                        <div>
                            <b>{ind.label}</b>
                            <div className="lab-row__hint">{ind.hint}</div>
                        </div>
                        <Radio.Group
                            optionType="button"
                            buttonStyle="solid"
                            options={RESULT_OPTIONS}
                            value={draft[ind.key] ?? undefined}
                            disabled={!canEdit || item.isExpired}
                            onChange={(e) => setDraft((p) => ({ ...p, [ind.key]: e.target.value as TestResultValue }))}
                        />
                    </div>
                ))}
            </div>

            <div className="lab-section">
                <div className="lab-section__head">
                    <h3>2. Xét nghiệm khuếch đại axit nucleic (NAT)</h3>
                </div>
                {natList.map((ind) => (
                    <div
                        key={ind.key}
                        className={`lab-row${draft[ind.key] === 'POSITIVE' ? ' is-pos' : ''}`}
                    >
                        <div>
                            <b>{ind.label}</b>
                            <div className="lab-row__hint">{ind.hint}</div>
                        </div>
                        <Radio.Group
                            optionType="button"
                            buttonStyle="solid"
                            options={RESULT_OPTIONS}
                            value={draft[ind.key] ?? undefined}
                            disabled={!canEdit || item.isExpired}
                            onChange={(e) => setDraft((p) => ({ ...p, [ind.key]: e.target.value as TestResultValue }))}
                        />
                    </div>
                ))}
            </div>

            <div className="lab-section">
                <div className="lab-section__head">
                    <h3>3. Định nhóm máu ABO 2 phương pháp &amp; Rh(D) / Weak D</h3>
                </div>
                <div className="lab-group" style={{ gridTemplateColumns: 'repeat(3, minmax(0, 1fr))' }}>
                    <Select
                        placeholder="ABO Huyết thanh mẫu (Xuôi)"
                        options={ABO_OPTIONS}
                        value={aboForward ?? undefined}
                        onChange={setAboForward}
                        disabled={!canEdit || item.isExpired}
                    />
                    <Select
                        placeholder="ABO Hồng cầu mẫu (Ngược)"
                        options={ABO_OPTIONS}
                        value={aboReverse ?? undefined}
                        onChange={setAboReverse}
                        disabled={!canEdit || item.isExpired}
                    />
                    <Select
                        placeholder="Yếu tố Rh ban đầu"
                        options={RH_OPTIONS}
                        value={rh ?? undefined}
                        onChange={(v) => {
                            setRh(v)
                            if (v !== 'NEGATIVE') setWeakD(null)
                        }}
                        disabled={!canEdit || item.isExpired}
                    />
                </div>

                {needsWeakD && (
                    <div style={{ marginTop: 12, display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 12, flexWrap: 'wrap' }}>
                        <div>
                            <b>Xét nghiệm Weak D (bắt buộc khi Rh âm) *</b>
                            <div className="lab-row__hint">Nếu Weak D dương tính, đơn vị máu được xếp loại Rh dương (+) theo TT 26.</div>
                        </div>
                        <Radio.Group
                            optionType="button"
                            buttonStyle="solid"
                            options={WEAK_D_OPTIONS}
                            value={weakD ?? undefined}
                            disabled={!canEdit || item.isExpired}
                            onChange={(e) => setWeakD(e.target.value as TestResultValue)}
                        />
                    </div>
                )}

                {aboMismatch && (
                    <Alert
                        style={{ marginTop: 12 }}
                        type="error"
                        showIcon
                        title={`Bất đồng định nhóm ABO 2 phương pháp: Huyết thanh mẫu (${aboForward}) khác Hồng cầu mẫu (${aboReverse}). Không thể lưu kết quả.`}
                    />
                )}

                {donorConfirmedMismatch && (
                    <Alert
                        style={{ marginTop: 12 }}
                        type="error"
                        showIcon
                        icon={<WarningOutlined />}
                        title={`CẢNH BÁO BẤT ĐỒNG NHÓM MÁU: Định nhóm ${confirmedGroup} khác nhóm đã được Lab khẳng định trước đó (${item.donorConfirmedBloodGroup})!`}
                        description="Khi lưu, hệ thống sẽ tự động KHÓA CỨNG túi máu và gửi cảnh báo khẩn cho Trưởng khoa để kiểm tra lại dây túi, không tự động ghi đè hồ sơ người hiến."
                    />
                )}

                {expectedMismatch && (
                    <Alert
                        style={{ marginTop: 12 }}
                        type="warning"
                        showIcon
                        icon={<WarningOutlined />}
                        title={`Nhóm máu định được (${confirmedGroup}) khác nhóm dự kiến ban đầu (${item.expectedBloodGroup}). Hồ sơ sẽ cập nhật sau khi Trưởng khoa phê duyệt.`}
                    />
                )}
            </div>

            <div className="lab-section">
                <div className="lab-section__head">
                    <h3>4. Nội kiểm chất lượng &amp; Lưu mẫu huyết thanh (2 năm)</h3>
                </div>
                <div style={{ display: 'grid', gap: 12 }}>
                    <Checkbox
                        checked={iqcPassed}
                        disabled={!canEdit || item.isExpired}
                        onChange={(e) => setIqcPassed(e.target.checked)}
                    >
                        Xác nhận mẻ chạy xét nghiệm đã đạt nội kiểm chất lượng (IQC)
                    </Checkbox>
                    {!iqcPassed && (
                        <Alert
                            type="error"
                            showIcon
                            title="Mẻ chạy chưa đạt nội kiểm IQC — hệ thống chặn ghi nhận kết quả."
                        />
                    )}
                    <div className="lab-group">
                        <InputNumber
                            style={{ width: '100%' }}
                            step={0.01}
                            min={0}
                            placeholder="Chỉ số S/CO (nếu có)"
                            value={scoValue}
                            disabled={!canEdit || item.isExpired}
                            onChange={(v) => setScoValue(typeof v === 'number' ? v : null)}
                        />
                        <Input
                            maxLength={100}
                            placeholder="Vị trí lưu mẫu huyết thanh 2 năm (VD: Tủ -20°C / Khay A3-12)"
                            value={serumSampleLocation}
                            disabled={!canEdit || item.isExpired}
                            onChange={(e) => setSerumSampleLocation(e.target.value)}
                        />
                    </div>
                    <Input.TextArea
                        rows={2}
                        maxLength={500}
                        placeholder="Ghi chú chuyên môn phòng xét nghiệm (nếu có)..."
                        value={notes}
                        disabled={!canEdit || item.isExpired}
                        onChange={(e) => setNotes(e.target.value)}
                    />
                </div>
            </div>

            <div
                className={`lab-verdict${verdict === 'FAILED' || donorConfirmedMismatch ? ' is-failed' : verdict === 'PASSED' ? ' is-passed' : ''}`}
                role="status"
            >
                {verdict === null && 'Chưa đủ dữ liệu: vui lòng nhập đủ 5 TTI, kháng thể bất thường, 3 chỉ số NAT và định nhóm ABO 2 phương pháp.'}
                {verdict === 'PASSED' && !donorConfirmedMismatch &&
                    `Kết luận: ĐẠT CHUẨN (${confirmedGroup ?? 'chưa đủ nhóm máu'}). Kết quả sẽ chuyển sang hàng chờ Trưởng khoa phê duyệt.`}
                {verdict === 'PASSED' && donorConfirmedMismatch &&
                    `Kết luận sàng lọc ĐẠT nhưng BẤT ĐỒNG NHÓM MÁU (${confirmedGroup} ≠ ${item.donorConfirmedBloodGroup}). Túi sẽ bị KHÓA CỨNG chờ Trưởng khoa thẩm định.`}
                {verdict === 'INCONCLUSIVE' &&
                    `Kết luận: CHƯA XÁC ĐỊNH / VÙNG XÁM (${[...grayzones.map((g) => g.label), ...(weakDGrayzone ? ['Weak D'] : [])].join(', ')}). Túi sẽ bị tạm khóa chờ kiểm tra lặp lại.`}
                {verdict === 'FAILED' &&
                    `Kết luận: KHÔNG ĐẠT (dương tính ${positives.map((p) => p.label).join(', ')}). Túi sẽ bị khóa cách ly vĩnh viễn chờ tiêu hủy.`}
            </div>

            {!canEdit && (
                <Alert style={{ marginTop: 12 }} type="warning" showIcon title="Bạn chỉ có quyền xem hàng chờ xét nghiệm." />
            )}

            <div className="inv-actions" style={{ marginTop: 16 }}>
                <Popconfirm
                    title={
                        verdict === 'FAILED'
                            ? 'Ghi nhận túi KHÔNG ĐẠT?'
                            : donorConfirmedMismatch
                              ? 'Ghi nhận ca BẤT ĐỒNG NHÓM MÁU?'
                              : 'Ghi nhận kết quả xét nghiệm?'
                    }
                    description={
                        verdict === 'FAILED'
                            ? 'Túi máu sẽ bị khóa cách ly chờ tiêu hủy và gửi cảnh báo khẩn cấp.'
                            : donorConfirmedMismatch
                              ? 'Túi máu sẽ bị khóa cứng và gửi cảnh báo cho Trưởng khoa kiểm tra lại dây túi.'
                              : 'Kết quả sẽ được lưu và chuyển sang hàng chờ Trưởng khoa phê duyệt.'
                    }
                    okText="Xác nhận lưu"
                    cancelText="Hủy"
                    okButtonProps={{ danger: verdict === 'FAILED' || donorConfirmedMismatch }}
                    disabled={!canSubmit}
                    onConfirm={submit}
                >
                    <Button
                        type="primary"
                        danger={verdict === 'FAILED' || donorConfirmedMismatch}
                        size="large"
                        disabled={!canSubmit}
                        loading={record.isPending}
                    >
                        {verdict === 'FAILED'
                            ? 'Ghi nhận không đạt & Khóa túi'
                            : donorConfirmedMismatch
                              ? 'Ghi nhận bất đồng & Khóa túi'
                              : 'Lưu kết quả & Gửi phê duyệt'}
                    </Button>
                </Popconfirm>
            </div>
        </SectionCard>
    )
}
