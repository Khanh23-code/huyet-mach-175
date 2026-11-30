import React, { useEffect, useState } from 'react'
import { Alert, Button, Checkbox, Form, Input, Modal, Table, message } from 'antd'
import { CheckCircleOutlined, DeleteOutlined, PrinterOutlined, RollbackOutlined } from '@ant-design/icons'
import { BarcodeScanBox, BarcodeSvg, BloodGroupTag } from '@/shared/components'
import { formatDateTime } from '@/shared/formatters/date'
import { playScanBeep, printBatchLabelSlip } from '@/shared/utils/scanSound'
import { useCreateAndDispatchReturnBatch, useEligibleReturnBags } from '../hooks'
import type { EligibleReturnBag, ReturnBatchChecklistDto, ReturnBatchDto } from '../types'
import './CreateReturnModal.css'

interface CreateReturnModalProps {
    open: boolean
    onClose: () => void
    bag: EligibleReturnBag | null
}

interface ModalReturnEntry {
    bag: EligibleReturnBag
    returnReason: string
    checklist: ReturnBatchChecklistDto
}

const DEFAULT_CHECKLIST: ReturnBatchChecklistDto = {
    isUnusedFullVolume: true,
    isBagIntact: true,
    isLabelClear: true,
    isStoredUnder30Mins: true,
}

export const CreateReturnModal: React.FC<CreateReturnModalProps> = ({ open, onClose, bag }) => {
    const [entries, setEntries] = useState<ModalReturnEntry[]>([])
    const [activeReason, setActiveReason] = useState('')
    const [scanError, setScanError] = useState<string | null>(null)
    const [createdBatch, setCreatedBatch] = useState<ReturnBatchDto | null>(null)

    const { data: pools } = useEligibleReturnBags({ enabled: open })
    const createBatchMutation = useCreateAndDispatchReturnBatch()

    useEffect(() => {
        if (!open) {
            setEntries([])
            setActiveReason('')
            setScanError(null)
            setCreatedBatch(null)
            return
        }
        if (bag) {
            setEntries([{ bag, returnReason: '', checklist: { ...DEFAULT_CHECKLIST } }])
        }
    }, [open, bag])

    const handleScanExtraBag = (rawCode: string) => {
        const code = rawCode.trim()
        if (!code) return
        const norm = code.toLowerCase()
        if (entries.some((e) => e.bag.barcode.trim().toLowerCase() === norm)) {
            playScanBeep('error')
            setScanError(`Túi ${code} đã có trong lô hoàn trả.`)
            return
        }
        const eligible = (pools?.eligibleBags ?? []).find((b) => b.barcode.trim().toLowerCase() === norm)
        if (!eligible) {
            playScanBeep('error')
            setScanError(`Không tìm thấy túi máu "${code}" đủ điều kiện hoàn trả thuộc khoa.`)
            return
        }
        playScanBeep('success')
        setScanError(null)
        setEntries((prev) => [
            ...prev,
            {
                bag: eligible,
                returnReason: activeReason.trim(),
                checklist: { ...DEFAULT_CHECKLIST },
            },
        ])
        message.success(`Đã thêm túi ${eligible.barcode} vào lô hoàn trả`)
    }

    const handleSubmit = async () => {
        if (entries.length === 0 || createBatchMutation.isPending) return
        const fallbackReason = activeReason.trim()
        const payloadItems = entries.map((e) => ({
            bagCode: e.bag.barcode,
            returnReason: (e.returnReason || fallbackReason).trim(),
            checklist: e.checklist,
        }))
        if (payloadItems.some((i) => !i.returnReason)) {
            message.warning('Vui lòng nhập lý do hoàn trả.')
            return
        }

        try {
            const batch = await createBatchMutation.mutateAsync({ items: payloadItems })
            playScanBeep('success')
            setCreatedBatch(batch)
        } catch {
            playScanBeep('error')
        }
    }

    const handlePrint = () => {
        if (!createdBatch) return
        printBatchLabelSlip({
            title: 'PHIẾU XUẤT TRẢ LÔ MÁU VỀ NGÂN HÀNG MÁU',
            batchCode: createdBatch.batchCode,
            metaRows: [
                { label: 'Mã Lô Hoàn trả', value: createdBatch.batchCode },
                { label: 'Khoa gửi trả', value: createdBatch.departmentName || 'Khoa Lâm sàng' },
                { label: 'Thời gian xuất trả', value: formatDateTime(createdBatch.dispatchedAt || createdBatch.createdAt) },
                { label: 'Số lượng túi', value: `${createdBatch.totalItems} túi` },
            ],
            items: createdBatch.items.map((i) => ({
                barcode: i.barcode,
                detail: `${i.componentName} (${i.bloodType}) · ${i.volumeMl} ml`,
                extra: i.returnReason,
            })),
        })
    }

    if (!bag && entries.length === 0 && !createdBatch) return null

    const primaryEntry = entries[0]
    const allChecked = entries.every(
        (e) =>
            e.checklist.isUnusedFullVolume &&
            e.checklist.isBagIntact &&
            e.checklist.isLabelClear &&
            e.checklist.isStoredUnder30Mins,
    )

    return (
        <Modal
            open={open}
            onCancel={onClose}
            footer={null}
            width={640}
            centered
            destroyOnClose
            className="create-return-modal"
        >
            {createdBatch ? (
                <div style={{ display: 'grid', gap: 16 }}>
                    <Alert
                        type="success"
                        showIcon
                        icon={<CheckCircleOutlined />}
                        message={`Đã chốt lô hoàn trả ${createdBatch.batchCode} (${createdBatch.totalItems} túi)`}
                        description="Dán mã barcode lô dưới đây lên thùng hoàn trả gửi về Ngân hàng máu."
                    />

                    <div style={{ textAlign: 'center', padding: 16, border: '1px dashed var(--c-border)', borderRadius: 10 }}>
                        <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)', marginBottom: 6 }}>
                            MÃ BARCODE LÔ HOÀN TRẢ
                        </div>
                        <div style={{ maxWidth: 300, margin: '0 auto' }}>
                            <BarcodeSvg value={createdBatch.batchCode} height={68} />
                        </div>
                        <div className="text-mono" style={{ fontSize: 18, fontWeight: 700, marginTop: 6 }}>
                            {createdBatch.batchCode}
                        </div>
                    </div>

                    <div className="return-modal__footer">
                        <Button onClick={onClose}>Đóng</Button>
                        <Button type="primary" icon={<PrinterOutlined />} onClick={handlePrint}>
                            In nhãn mã lô
                        </Button>
                    </div>
                </div>
            ) : (
                <>
                    <div className="return-modal__header">
                        <div className="return-modal__icon">
                            <RollbackOutlined />
                        </div>
                        <div>
                            <h3 className="return-modal__title">Đóng gói &amp; Xuất lô hoàn trả túi máu</h3>
                            <p className="return-modal__subtitle">
                                Quét thêm túi vào thùng (nếu có nhiều túi), nhập lý do trả và chốt sinh mã lô gửi BBNK.
                            </p>
                        </div>
                    </div>

                    {primaryEntry && (
                        <div className="return-modal__info-box">
                            <div className="return-modal__info-row">
                                <span>Túi đã chọn ({entries.length} túi)</span>
                                <strong style={{ color: 'var(--c-primary)', fontFamily: 'var(--font-mono)' }}>
                                    {entries.map((e) => e.bag.barcode).join(', ')}
                                </strong>
                            </div>
                            <div className="return-modal__info-row">
                                <span>Người bệnh</span>
                                <span>{primaryEntry.bag.patientName} ({primaryEntry.bag.patientCode})</span>
                            </div>
                            <div className="return-modal__info-row">
                                <span>Chế phẩm</span>
                                <span style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}>
                                    <span>{primaryEntry.bag.componentName} - {primaryEntry.bag.volumeMl} ml</span>
                                    <BloodGroupTag value={primaryEntry.bag.bloodType} size="sm" />
                                </span>
                            </div>
                        </div>
                    )}

                    <div style={{ marginBottom: 14 }}>
                        <BarcodeScanBox
                            title="Quét thêm túi vào cùng lô hoàn trả (tùy chọn)"
                            description="Quét thêm barcode các túi máu khác trong khoa muốn gửi trả cùng thùng."
                            placeholder="Quét barcode túi máu..."
                            submitLabel="Thêm túi"
                            errorMessage={scanError}
                            onClearError={() => setScanError(null)}
                            onScan={handleScanExtraBag}
                            clearOnSuccess
                        />
                    </div>

                    {entries.length > 1 && (
                        <Table
                            size="small"
                            rowKey={(r) => r.bag.allocationId}
                            pagination={false}
                            style={{ marginBottom: 12 }}
                            dataSource={entries}
                            columns={[
                                {
                                    title: 'Mã túi',
                                    render: (_, r) => <span className="text-mono" style={{ fontWeight: 700 }}>{r.bag.barcode}</span>,
                                },
                                {
                                    title: 'Chế phẩm',
                                    render: (_, r) => `${r.bag.componentName} (${r.bag.bloodType})`,
                                },
                                {
                                    title: 'Lý do riêng',
                                    render: (_, r) => (
                                        <Input
                                            size="small"
                                            placeholder="Dùng lý do chung bên dưới nếu trống"
                                            value={r.returnReason}
                                            onChange={(e) =>
                                                setEntries((prev) =>
                                                    prev.map((it) =>
                                                        it.bag.allocationId === r.bag.allocationId
                                                            ? { ...it, returnReason: e.target.value }
                                                            : it,
                                                    ),
                                                )
                                            }
                                        />
                                    ),
                                },
                                {
                                    title: '',
                                    width: 48,
                                    render: (_, r) =>
                                        entries.length > 1 && (
                                            <Button
                                                type="text"
                                                danger
                                                size="small"
                                                icon={<DeleteOutlined />}
                                                onClick={() =>
                                                    setEntries((prev) =>
                                                        prev.filter((it) => it.bag.allocationId !== r.bag.allocationId),
                                                    )
                                                }
                                            />
                                        ),
                                },
                            ]}
                        />
                    )}

                    <Form layout="vertical">
                        {primaryEntry && (
                            <div className="return-modal__checklist">
                                <div className="return-modal__checklist-title">
                                    Bảng kiểm an toàn sinh học (áp dụng cho túi đầu tiên / mặc định lô)
                                </div>
                                <Checkbox
                                    checked={primaryEntry.checklist.isUnusedFullVolume}
                                    onChange={(e) =>
                                        setEntries((prev) =>
                                            prev.map((it, i) =>
                                                i === 0
                                                    ? { ...it, checklist: { ...it.checklist, isUnusedFullVolume: e.target.checked } }
                                                    : it,
                                            ),
                                        )
                                    }
                                >
                                    Túi máu nguyên vẹn, còn đủ thể tích quy chuẩn, chưa đâm kim truyền.
                                </Checkbox>
                                <Checkbox
                                    checked={primaryEntry.checklist.isBagIntact}
                                    onChange={(e) =>
                                        setEntries((prev) =>
                                            prev.map((it, i) =>
                                                i === 0
                                                    ? { ...it, checklist: { ...it.checklist, isBagIntact: e.target.checked } }
                                                    : it,
                                            ),
                                        )
                                    }
                                >
                                    Vỏ túi không rách vỡ, rò rỉ, dây nối hàn kín an toàn.
                                </Checkbox>
                                <Checkbox
                                    checked={primaryEntry.checklist.isLabelClear}
                                    onChange={(e) =>
                                        setEntries((prev) =>
                                            prev.map((it, i) =>
                                                i === 0
                                                    ? { ...it, checklist: { ...it.checklist, isLabelClear: e.target.checked } }
                                                    : it,
                                            ),
                                        )
                                    }
                                >
                                    Nhãn túi máu rõ ràng, mã vạch nguyên vẹn.
                                </Checkbox>
                                <Checkbox
                                    checked={primaryEntry.checklist.isStoredUnder30Mins}
                                    onChange={(e) =>
                                        setEntries((prev) =>
                                            prev.map((it, i) =>
                                                i === 0
                                                    ? { ...it, checklist: { ...it.checklist, isStoredUnder30Mins: e.target.checked } }
                                                    : it,
                                            ),
                                        )
                                    }
                                >
                                    Thời gian rời tủ lạnh dưới 30 phút, bảo quản đúng quy cách.
                                </Checkbox>
                            </div>
                        )}

                        {!allChecked && (
                            <Alert
                                type="warning"
                                showIcon
                                style={{ marginTop: 12 }}
                                message="Có túi chưa đạt đủ 4 tiêu chí — BBNK sẽ gắn cờ bắt buộc tiêu hủy"
                            />
                        )}

                        <Form.Item label="Lý do hoàn trả máu" required style={{ marginTop: 16 }}>
                            <Input.TextArea
                                rows={2}
                                maxLength={255}
                                showCount
                                placeholder="Ví dụ: Người bệnh hoãn phẫu thuật / thay đổi phác đồ điều trị..."
                                value={activeReason}
                                onChange={(e) => setActiveReason(e.target.value)}
                            />
                        </Form.Item>

                        <div className="return-modal__footer">
                            <Button onClick={onClose} disabled={createBatchMutation.isPending}>
                                Hủy
                            </Button>
                            <Button
                                type="primary"
                                danger
                                loading={createBatchMutation.isPending}
                                onClick={() => void handleSubmit()}
                                disabled={
                                    entries.length === 0 ||
                                    (!activeReason.trim() && entries.some((e) => !e.returnReason.trim()))
                                }
                                icon={<RollbackOutlined />}
                            >
                                Chốt hoàn trả &amp; Sinh mã lô ({entries.length} túi)
                            </Button>
                        </div>
                    </Form>
                </>
            )}
        </Modal>
    )
}
