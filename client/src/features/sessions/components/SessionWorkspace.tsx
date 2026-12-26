import { useEffect, useState } from 'react'
import { Alert, App, Button, Descriptions, Input, InputNumber, Select } from 'antd'
import {
    CheckCircleOutlined,
    CheckOutlined,
    ExclamationCircleOutlined,
    PlayCircleFilled,
    PrinterOutlined,
    ScanOutlined,
} from '@ant-design/icons'
import { initials } from '@/shared/utils/string'
import { fmtBlood } from '@/shared/formatters/medical'
import { fmtDate, fmtDateTime } from '@/shared/formatters/date'
import { parseApiError } from '@/services/apiError'
import {
    useBagLots,
    useCompleteCollection,
    useStartCollection,
    useVerifySampleTube,
} from '../hooks'
import { useElapsed } from '../useElapsed'
import { SESSION_META, fmtElapsed, parseUtc, volumeMl } from '../format'
import { BloodGroupTag, SectionCard, StatusPill } from '@/shared/components'
import BarcodeSvg from '@/shared/components/BarcodeSvg'
import LabelPreviewModal from './LabelPreviewModal'
import PostDonationSection from './PostDonationSection'
import type { SessionDetail } from '../types'

interface Props {
    detail: SessionDetail
    canEdit: boolean
    onOpenBagLots: () => void
    onClosed: () => void
}

const SLOW_WARNING_SECONDS = 12 * 60
const CRITICAL_SLOW_SECONDS = 15 * 60

const BAG_TYPE_TEXT: Record<string, string> = {
    SINGLE: 'Túi đơn',
    DOUBLE: 'Túi đôi',
    TRIPLE: 'Túi ba',
    QUADRUPLE: 'Túi tư',
}

export default function SessionWorkspace({ detail, canEdit, onOpenBagLots, onClosed }: Props) {
    const { modal, message } = App.useApp()
    const startM = useStartCollection()
    const verifyTubeM = useVerifySampleTube()
    const completeM = useCompleteCollection()

    const { data: activeBagLots = [] } = useBagLots({ activeOnly: true, includeExpired: false })

    const waiting = detail.status === 'WAITING_COLLECTION'
    const bag = detail.bloodBag ?? null
    const editable = canEdit && waiting
    const missingBlood = !detail.donor.bloodType || !detail.donor.rhFactor
    const isMutating = startM.isPending || verifyTubeM.isPending || completeM.isPending

    const [selectedBagLotId, setSelectedBagLotId] = useState<string | undefined>(undefined)
    useEffect(() => {
        if (!selectedBagLotId && activeBagLots.length > 0) {
            setSelectedBagLotId(activeBagLots[0].bagLotId)
        }
    }, [activeBagLots, selectedBagLotId])

    const [tubeInput, setTubeInput] = useState('')
    const [manualBaseMs, setManualBaseMs] = useState<number | null>(null)
    const serverStartIso = detail.needleInAt ?? bag?.collectedAt ?? null
    const bagBaseMs = waiting && serverStartIso ? parseUtc(serverStartIso) : null
    const baseMs = manualBaseMs ?? bagBaseMs

    const targetVolume = volumeMl(detail.targetVolumeMl)
    const minAllowedVolume = Math.ceil(targetVolume * 0.9)
    const maxAllowedVolume = Math.floor(targetVolume * 1.1)

    const [volume, setVolume] = useState<number | null>(() => targetVolume)
    const [note, setNote] = useState(detail.collectionIncident ?? '')
    const [noteError, setNoteError] = useState(false)
    const [previewOpen, setPreviewOpen] = useState(false)

    const volumeOutOfRange =
        volume === null ||
        !Number.isFinite(volume) ||
        volume < minAllowedVolume ||
        volume > maxAllowedVolume

    const running = waiting && baseMs !== null
    const base = waiting ? baseMs : serverStartIso ? parseUtc(serverStartIso) : null
    const endIso = !waiting ? (detail.needleOutAt ?? detail.completedAt ?? null) : null
    const end = endIso ? parseUtc(endIso) : null
    const liveElapsed = useElapsed(base, end, running)
    const elapsed = !waiting && detail.collectionDurationSeconds != null ? detail.collectionDurationSeconds : liveElapsed

    const isSlowWarning = elapsed > SLOW_WARNING_SECONDS
    const isCriticalSlow = elapsed > CRITICAL_SLOW_SECONDS
    const sampleTubeVerified = Boolean(detail.sampleTubeVerified)

    const meta = SESSION_META[detail.status]
    const screening = detail.screeningSummary

    const handleStart = () => {
        if (isMutating) return
        if (!selectedBagLotId) {
            message.warning('Vui lòng chọn Lô túi lấy máu còn hạn trước khi bắt đầu.')
            return
        }
        startM.mutate(
            { sessionId: detail.sessionId, bagLotId: selectedBagLotId },
            {
                onSuccess: (res) => {
                    setManualBaseMs(res.needleInAt ? parseUtc(res.needleInAt) : Date.now())
                    message.success(res.message)
                    setPreviewOpen(true)
                },
                onError: (e) => message.error(parseApiError(e).message),
            },
        )
    }

    const handleVerifySampleTube = async (overrideCode?: string) => {
        const code = (overrideCode ?? tubeInput).trim()
        if (!code) {
            message.warning('Vui lòng quét hoặc nhập mã vạch ống mẫu xét nghiệm.')
            return
        }
        try {
            await verifyTubeM.mutateAsync({ sessionId: detail.sessionId, scannedBarcode: code })
            message.success('Đã xác nhận khớp mã vạch túi máu và ống mẫu xét nghiệm!')
            setTubeInput('')
        } catch (err) {
            message.error(parseApiError(err).message)
        }
    }

    const closeAsync = async (status: 'COMPLETED' | 'ABORTED') => {
        try {
            const res = await completeM.mutateAsync({
                sessionId: detail.sessionId,
                body:
                    status === 'COMPLETED'
                        ? {
                              status,
                              actualVolumeMl: volume ?? targetVolume,
                              collectionIncident: note.trim() || undefined,
                          }
                        : { status, collectionIncident: note.trim() },
            })
            message.success(res.message)
            onClosed()
        } catch (e) {
            message.error(parseApiError(e).message)
            throw e
        }
    }

    const handleComplete = () => {
        if (isMutating || !bag) return
        if (!sampleTubeVerified) {
            message.warning('Vui lòng quét đối chiếu khớp mã vạch túi máu và ống mẫu trước khi hoàn tất.')
            return
        }
        if (volumeOutOfRange) {
            message.error(
                `Thể tích thực tế phải nằm trong ngưỡng ±10% của chỉ định ${targetVolume} ml (${minAllowedVolume}–${maxAllowedVolume} ml). Nếu không đạt, vui lòng ghi nhận phản ứng bất lợi để hủy phiên.`,
            )
            return
        }
        if (isCriticalSlow && !note.trim()) {
            setNoteError(true)
            message.error('Thời gian lấy máu vượt quá 15 phút — bắt buộc nhập lý do giải trình hoặc ghi nhận hủy phiên.')
            return
        }
        modal.confirm({
            title: 'Xác nhận hoàn tất phiên hiến máu?',
            icon: <CheckOutlined style={{ color: 'var(--c-primary)' }} />,
            content: `Thể tích thu thập ghi nhận: ${volume} ml (chỉ định ${targetVolume} ml ±10%) - Thời lượng: ${fmtElapsed(elapsed)}. Sau khi hoàn tất, phiên lấy máu sẽ chốt và mở bước theo dõi hậu hiến.`,
            okText: 'Hoàn tất',
            cancelText: 'Kiểm tra lại',
            onOk: () => closeAsync('COMPLETED'),
        })
    }

    const handleAbort = () => {
        if (isMutating) return
        if (!note.trim()) {
            setNoteError(true)
            message.warning('Vui lòng mô tả sự cố / phản ứng bất lợi trước khi ghi nhận')
            return
        }
        modal.confirm({
            title: 'Ghi nhận phản ứng bất lợi?',
            icon: <ExclamationCircleOutlined />,
            content: 'Phiên lấy máu sẽ bị hủy và túi máu đã tạo (nếu có) sẽ bị loại bỏ.',
            okText: 'Ghi nhận',
            cancelText: 'Quay lại',
            okButtonProps: { danger: true },
            onOk: () => closeAsync('ABORTED'),
        })
    }

    return (
        <>
            <SectionCard>
                <div className="ss-donor">
                    <span className="ss-avatar ss-avatar--lg">{initials(detail.donor.fullName)}</span>
                    <div className="ss-donor-main">
                        <div className="ss-donor-top">
                            <StatusPill tone={waiting ? 'success' : meta.tone}>
                                {waiting ? 'Đạt tiêu chuẩn' : meta.label}
                            </StatusPill>
                        </div>
                        <h2 className="ss-donor-name">{detail.donor.fullName}</h2>
                        <div className="ss-donor-meta">
                            <span>{detail.donor.donorCode} - Nhóm máu</span>
                            <BloodGroupTag value={fmtBlood(detail.donor.bloodType, detail.donor.rhFactor)} size="sm" />
                        </div>
                    </div>
                </div>

                {screening && (
                    <Descriptions
                        size="small"
                        column={{ xs: 1, sm: 2, md: 3 }}
                        bordered
                        style={{ marginTop: 16 }}
                        title={<span style={{ fontSize: 13, fontWeight: 600 }}>Tóm tắt khám sàng lọc</span>}
                    >
                        <Descriptions.Item label="Cân nặng">
                            {screening.weightKg != null ? `${screening.weightKg} kg` : '—'}
                        </Descriptions.Item>
                        <Descriptions.Item label="Huyết áp">
                            {screening.bloodPressure ? `${screening.bloodPressure} mmHg` : '—'}
                        </Descriptions.Item>
                        <Descriptions.Item label="Mạch">
                            {screening.pulse != null ? `${screening.pulse} lần/phút` : '—'}
                        </Descriptions.Item>
                        <Descriptions.Item label="Hemoglobin">
                            {screening.hemoglobinLevel != null ? `${screening.hemoglobinLevel} g/L` : '—'}
                        </Descriptions.Item>
                        <Descriptions.Item label="Bác sĩ khám" span={2}>
                            {screening.doctorName ?? '—'}
                            {screening.screenedAt ? ` (${fmtDateTime(screening.screenedAt)})` : ''}
                        </Descriptions.Item>
                        {screening.clinicalNotes && (
                            <Descriptions.Item label="Ghi chú bác sĩ" span={3}>
                                {screening.clinicalNotes}
                            </Descriptions.Item>
                        )}
                    </Descriptions>
                )}
            </SectionCard>

            <SectionCard>
                <div className="ss-panel">
                    {editable && !bag && (
                        <div className="ss-field">
                            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 4 }}>
                                <label style={{ fontWeight: 600 }}>Lô túi lấy máu *</label>
                                <Button size="small" type="link" onClick={onOpenBagLots}>
                                    Quản lý lô túi
                                </Button>
                            </div>
                            <Select
                                size="large"
                                style={{ width: '100%' }}
                                placeholder="Chọn lô túi lấy máu còn hạn sử dụng..."
                                value={selectedBagLotId}
                                onChange={setSelectedBagLotId}
                                options={activeBagLots.map((l) => ({
                                    value: l.bagLotId,
                                    label: `${l.lotNumber} - ${BAG_TYPE_TEXT[l.bagType] ?? l.bagType} - ${l.anticoagulantType.replace('_', '-')} (Máu toàn phần ${l.wholeBloodLifeDays} ngày) - HSD lô: ${fmtDate(l.expiryDate)}`,
                                }))}
                            />
                            {activeBagLots.length === 0 && (
                                <span className="ss-err">
                                    Chưa có lô túi lấy máu nào đang hoạt động. Bấm &quot;Quản lý lô túi&quot; để khai báo.
                                </span>
                            )}
                        </div>
                    )}

                    <h3 className="ss-h">Thể tích thu thập thực tế</h3>
                    {waiting ? (
                        <div className="ss-field">
                            <InputNumber
                                min={1}
                                max={600}
                                precision={0}
                                addonAfter="ml"
                                value={volume}
                                disabled={!editable || isMutating}
                                status={volumeOutOfRange ? 'error' : undefined}
                                onChange={(val) => setVolume(typeof val === 'number' ? val : null)}
                                style={{ width: 220 }}
                                placeholder={`Nhập thể tích (${minAllowedVolume}–${maxAllowedVolume})`}
                            />
                            <div className="ss-muted ss-hint">
                                Chỉ định của bác sĩ: <b>{targetVolume} ml</b> — Ngưỡng hợp lệ ±10%: <b>{minAllowedVolume}–{maxAllowedVolume} ml</b>.
                            </div>
                            {volumeOutOfRange && (
                                <span className="ss-err">
                                    Thể tích nằm ngoài sai số ±10% ({minAllowedVolume}–{maxAllowedVolume} ml), không đủ điều kiện hoàn tất — vui lòng ghi nhận sự cố nếu lấy thiếu/quá thể tích.
                                </span>
                            )}
                        </div>
                    ) : (
                        <div className="ss-chips">
                            <span className="ss-chip is-active">{detail.actualVolumeMl ?? 0} ml</span>
                        </div>
                    )}

                    {editable && missingBlood && !bag && (
                        <Alert
                            type="error"
                            showIcon
                            title="Người hiến chưa có nhóm máu"
                            description="Không thể bắt đầu lấy máu và in tem. Cần cập nhật nhóm máu (ABO + Rh) ở bước khám sàng lọc."
                        />
                    )}

                    <h3 className="ss-h">Bộ đếm thời gian phiên (Chọc kim → Rút kim)</h3>
                    <div className="ss-timer">
                        <div
                            className="ss-timer-value"
                            style={{
                                color: isCriticalSlow
                                    ? 'var(--c-danger)'
                                    : isSlowWarning
                                      ? 'var(--c-warning)'
                                      : undefined,
                            }}
                            aria-live="off"
                        >
                            {fmtElapsed(elapsed)}
                        </div>
                        <div className="ss-muted">
                            mm:ss — Thời gian lấy máu
                            {detail.needleInAt ? ` (Chọc kim: ${fmtDateTime(detail.needleInAt)})` : ''}
                        </div>
                        {editable && (
                            <div className="ss-timer-actions">
                                <Button
                                    type="primary"
                                    icon={<PlayCircleFilled />}
                                    loading={startM.isPending}
                                    disabled={baseMs !== null || !!bag || missingBlood || !selectedBagLotId || isMutating}
                                    onClick={handleStart}
                                >
                                    {baseMs !== null || bag ? 'Đang lấy máu' : 'Bắt đầu (Chọc kim)'}
                                </Button>
                            </div>
                        )}
                    </div>

                    {isCriticalSlow ? (
                        <Alert
                            type="error"
                            showIcon
                            title="Cảnh báo đỏ: Thời gian lấy máu vượt quá 15 phút!"
                            description="Theo Thông tư 26/2013/TT-BYT, máu lấy quá 15 phút có nguy cơ đông cục. Bắt buộc ghi rõ lý do giải trình / hạn chế chế phẩm vào ô ghi chú nếu vẫn hoàn tất, hoặc bấm Ghi nhận phản ứng bất lợi để hủy phiên."
                        />
                    ) : isSlowWarning || detail.isSlowCollectionWarning ? (
                        <Alert
                            type="warning"
                            showIcon
                            title="Cảnh báo lấy máu chậm (> 12 phút)"
                            description="Thời gian thu gom vượt quá 12 phút — lưu ý hạn chế tách tiểu cầu và huyết tương tươi đông lạnh theo TT 26/2013/TT-BYT."
                        />
                    ) : waiting ? (
                        <Alert
                            type="info"
                            showIcon
                            title="Thời gian lấy máu tiêu chuẩn: 8–10 phút (cảnh báo > 12 phút, tối đa 15 phút)"
                            description="Dừng ngay nếu người hiến có dấu hiệu bất thường."
                        />
                    ) : null}

                    {bag && (
                        <>
                            <h3 className="ss-h">Nhãn túi máu &amp; Đối chiếu ống mẫu xét nghiệm</h3>
                            <div className="ss-bag">
                                <div className="ss-bag-code">
                                    <BarcodeSvg value={bag.barcode} height={48} />
                                    <code className="ss-mono">{bag.barcode}</code>
                                </div>
                                <div className="ss-bag-info">
                                    <StatusPill tone="danger" dot={false}>
                                        CHƯA XÉT NGHIỆM – CẤM CẤP PHÁT LÂM SÀNG
                                    </StatusPill>
                                    <span>Thể tích túi: <b>{bag.volumeMl} ml</b></span>
                                    {bag.bagLotNumber && (
                                        <span>
                                            Lô túi: <b>{bag.bagLotNumber}</b>
                                            {bag.anticoagulantType ? ` (${bag.anticoagulantType.replace('_', '-')})` : ''}
                                        </span>
                                    )}
                                    <span>
                                        Thu thập: {fmtDateTime(bag.collectedAt)}
                                        {bag.expiredAt ? ` - HSD: ${fmtDate(bag.expiredAt)}` : ''}
                                    </span>
                                    <Button icon={<PrinterOutlined />} onClick={() => setPreviewOpen(true)}>
                                        Xem trước &amp; in tem
                                    </Button>
                                </div>
                            </div>

                            {waiting && (
                                <div
                                    style={{
                                        padding: 12,
                                        borderRadius: 10,
                                        border: `1px solid ${sampleTubeVerified ? 'var(--c-success)' : 'var(--c-warning)'}`,
                                        background: 'var(--c-surface-muted)',
                                        display: 'grid',
                                        gap: 8,
                                    }}
                                >
                                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8 }}>
                                        <span style={{ fontWeight: 600, fontSize: 13 }}>
                                            Đối chiếu mã vạch túi máu &amp; ống mẫu xét nghiệm
                                        </span>
                                        {sampleTubeVerified ? (
                                            <StatusPill tone="success">
                                                <CheckCircleOutlined /> Đã khớp ({fmtDateTime(detail.sampleTubeVerifiedAt)})
                                            </StatusPill>
                                        ) : (
                                            <StatusPill tone="warning">Chưa đối chiếu (Bắt buộc trước khi hoàn tất)</StatusPill>
                                        )}
                                    </div>
                                    {editable && !sampleTubeVerified && (
                                        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                                            <Input
                                                style={{ flex: 1, minWidth: 220 }}
                                                prefix={<ScanOutlined />}
                                                placeholder="Quét hoặc nhập mã vạch dán trên ống mẫu..."
                                                value={tubeInput}
                                                onChange={(e) => setTubeInput(e.target.value)}
                                                onPressEnter={() => void handleVerifySampleTube()}
                                            />
                                            <Button
                                                type="primary"
                                                loading={verifyTubeM.isPending}
                                                onClick={() => void handleVerifySampleTube()}
                                            >
                                                Xác nhận khớp
                                            </Button>
                                            <Button
                                                size="middle"
                                                disabled={verifyTubeM.isPending}
                                                onClick={() => void handleVerifySampleTube(bag.barcode)}
                                            >
                                                Khớp nhanh bằng mã túi
                                            </Button>
                                        </div>
                                    )}
                                </div>
                            )}
                        </>
                    )}

                    <div className="ss-field">
                        <label htmlFor="ss-note">
                            Ghi chú sự cố / quan sát {isCriticalSlow ? '(Bắt buộc do > 15 phút)' : ''}
                        </label>
                        <Input.TextArea
                            id="ss-note"
                            rows={3}
                            value={note}
                            maxLength={500}
                            showCount
                            disabled={!editable || isMutating}
                            status={noteError ? 'error' : undefined}
                            placeholder="Mô tả sự cố, quan sát bất thường trong quá trình lấy máu..."
                            onChange={(e) => {
                                setNote(e.target.value)
                                setNoteError(false)
                            }}
                        />
                        {noteError && (
                            <span className="ss-err">
                                Bắt buộc nhập ghi chú khi ghi nhận phản ứng bất lợi hoặc thời gian lấy vượt 15 phút
                            </span>
                        )}
                    </div>

                    {!waiting && (
                        <Alert
                            type={detail.status === 'COMPLETED' ? 'success' : 'error'}
                            showIcon
                            title={detail.status === 'COMPLETED' ? 'Phiên lấy máu đã hoàn tất' : 'Phiên lấy máu đã bị hủy do sự cố'}
                            description={`${detail.phlebotomistName ?? '—'} - ${fmtDateTime(detail.completedAt)} - Thời lượng: ${fmtElapsed(elapsed)}`}
                        />
                    )}

                    {editable && (
                        <div className="ss-actions">
                            <Button
                                danger
                                type="primary"
                                loading={completeM.isPending}
                                disabled={isMutating}
                                onClick={handleAbort}
                            >
                                Ghi nhận phản ứng bất lợi
                            </Button>
                            <Button
                                type="primary"
                                icon={<CheckOutlined />}
                                loading={completeM.isPending}
                                disabled={!bag || !sampleTubeVerified || volumeOutOfRange || isMutating}
                                title={
                                    !bag
                                        ? 'Bấm "Bắt đầu" và in tem trước khi hoàn tất'
                                        : !sampleTubeVerified
                                          ? 'Vui lòng xác nhận đối chiếu khớp mã vạch ống mẫu trước khi hoàn tất'
                                          : volumeOutOfRange
                                            ? `Thể tích thực tế phải trong khoảng ${minAllowedVolume}–${maxAllowedVolume} ml (±10%)`
                                            : undefined
                                }
                                onClick={handleComplete}
                            >
                                Hoàn tất phiên hiến
                            </Button>
                        </div>
                    )}

                    {!canEdit && waiting && <div className="ss-muted">Bạn chỉ có quyền xem phiên lấy máu.</div>}
                </div>
            </SectionCard>

            {detail.status === 'COMPLETED' && (
                <PostDonationSection detail={detail} canEdit={canEdit} />
            )}

            {bag && <LabelPreviewModal open={previewOpen} bag={bag} onClose={() => setPreviewOpen(false)} />}
        </>
    )
}
