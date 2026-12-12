import { useState } from 'react'
import { Alert, App, Button, Descriptions, Input, InputNumber } from 'antd'
import {
    CheckOutlined,
    ExclamationCircleOutlined,
    PlayCircleFilled,
    PrinterOutlined,
} from '@ant-design/icons'
import { initials } from '@/shared/utils/string'
import { fmtBlood } from '@/shared/formatters/medical'
import { fmtDateTime } from '@/shared/formatters/date'
import { parseApiError } from '@/services/apiError'
import { useCompleteCollection, useStartCollection } from '../hooks'
import { useElapsed } from '../useElapsed'
import { SESSION_META, fmtElapsed, parseUtc, volumeMl } from '../format'
import { BloodGroupTag, SectionCard, StatusPill } from '@/shared/components'
import BarcodeSvg from '@/shared/components/BarcodeSvg'
import LabelPreviewModal from './LabelPreviewModal'
import type { SessionDetail } from '../types'

interface Props {
    detail: SessionDetail
    canEdit: boolean
    onClosed: () => void
}

export default function SessionWorkspace({ detail, canEdit, onClosed }: Props) {
    const { modal, message } = App.useApp()
    const startM = useStartCollection()
    const completeM = useCompleteCollection()

    const waiting = detail.status === 'WAITING_COLLECTION'
    const bag = detail.bloodBag ?? null
    const editable = canEdit && waiting
    const missingBlood = !detail.donor.bloodType || !detail.donor.rhFactor
    const isMutating = startM.isPending || completeM.isPending

    const [manualBaseMs, setManualBaseMs] = useState<number | null>(null)
    const bagBaseMs = waiting && bag ? parseUtc(bag.collectedAt) : null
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
    const base = waiting ? baseMs : bag ? parseUtc(bag.collectedAt) : null
    const end = !waiting && detail.completedAt ? parseUtc(detail.completedAt) : null
    const elapsed = useElapsed(base, end, running)

    const meta = SESSION_META[detail.status]
    const screening = detail.screeningSummary

    const handleStart = () => {
        if (isMutating) return
        startM.mutate(detail.sessionId, {
            onSuccess: (res) => {
                setManualBaseMs(res.isNewBag ? Date.now() : parseUtc(res.collectedAt))
                message.success(res.message)
                setPreviewOpen(true)
            },
            onError: (e) => message.error(parseApiError(e).message),
        })
    }

    const closeAsync = async (status: 'COMPLETED' | 'ABORTED') => {
        try {
            const res = await completeM.mutateAsync({
                sessionId: detail.sessionId,
                body:
                    status === 'COMPLETED'
                        ? { status, actualVolumeMl: volume ?? targetVolume, collectionIncident: note.trim() || undefined }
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
        if (volumeOutOfRange) {
            message.error(
                `Thể tích thực tế phải nằm trong ngưỡng ±10% của chỉ định ${targetVolume} ml (${minAllowedVolume}–${maxAllowedVolume} ml). Nếu không đạt, vui lòng ghi nhận phản ứng bất lợi để hủy phiên.`,
            )
            return
        }
        modal.confirm({
            title: 'Xác nhận hoàn tất phiên hiến máu?',
            icon: <CheckOutlined style={{ color: 'var(--c-primary)' }} />,
            content: `Thể tích thu thập ghi nhận: ${volume} ml (chỉ định ${targetVolume} ml ±10%). Sau khi hoàn tất, phiên lấy máu sẽ được chốt và chuyển túi máu vào quy trình xử lý.`,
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
                    <h3 className="ss-h">Bộ đếm thời gian phiên</h3>
                    <div className="ss-timer">
                        <div className="ss-timer-value" aria-live="off">{fmtElapsed(elapsed)}</div>
                        <div className="ss-muted">mm:ss — Thời gian lấy máu</div>
                        {editable && (
                            <div className="ss-timer-actions">
                                <Button
                                    type="primary"
                                    icon={<PlayCircleFilled />}
                                    loading={startM.isPending}
                                    disabled={baseMs !== null || !!bag || missingBlood || isMutating}
                                    onClick={handleStart}
                                >
                                    {baseMs !== null || bag ? 'Đang lấy máu' : 'Bắt đầu'}
                                </Button>
                            </div>
                        )}
                    </div>

                    {bag && (
                        <>
                            <h3 className="ss-h">Nhãn túi máu</h3>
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
                                    <span>Thu thập: {fmtDateTime(bag.collectedAt)}</span>
                                    <Button icon={<PrinterOutlined />} onClick={() => setPreviewOpen(true)}>
                                        Xem trước &amp; in tem
                                    </Button>
                                </div>
                            </div>
                        </>
                    )}

                    <div className="ss-field">
                        <label htmlFor="ss-note">Ghi chú sự cố / quan sát</label>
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
                        {noteError && <span className="ss-err">Bắt buộc nhập khi ghi nhận phản ứng bất lợi</span>}
                    </div>

                    {waiting && (
                        <Alert
                            type="warning"
                            showIcon
                            title="Thời gian lấy máu tiêu chuẩn: 8–10 phút"
                            description="Dừng ngay nếu người hiến có dấu hiệu bất thường."
                        />
                    )}

                    {!waiting && (
                        <Alert
                            type={detail.status === 'COMPLETED' ? 'success' : 'error'}
                            showIcon
                            title={detail.status === 'COMPLETED' ? 'Phiên lấy máu đã hoàn tất' : 'Phiên lấy máu đã bị hủy do sự cố'}
                            description={`${detail.phlebotomistName ?? '—'} - ${fmtDateTime(detail.completedAt)}`}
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
                                disabled={!bag || volumeOutOfRange || isMutating}
                                title={
                                    !bag
                                        ? 'Bấm "Bắt đầu" và in tem trước khi hoàn tất'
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

            {bag && <LabelPreviewModal open={previewOpen} bag={bag} onClose={() => setPreviewOpen(false)} />}
        </>
    )
}