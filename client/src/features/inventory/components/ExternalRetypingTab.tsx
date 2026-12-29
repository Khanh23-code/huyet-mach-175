import { useState } from 'react'
import { Alert, App, Button, Empty, Input, Modal, Radio, Select, Table } from 'antd'
import { CheckCircleOutlined, ReloadOutlined, WarningOutlined } from '@ant-design/icons'
import { parseApiError } from '@/services/apiError'
import { BloodGroupTag, SectionCard, StatusPill } from '@/shared/components'
import { fmtDateTime } from '@/shared/formatters/date'
import { ABO_OPTIONS, RH_OPTIONS, WEAK_D_OPTIONS, formatGroup } from '../labTestsFormat'
import { useConfirmExternalBloodGroup, useExternalPendingRetyping } from '../labTestsHooks'
import type { AboType, ExternalPendingRetypingItem, RhValue, TestResultValue } from '../labTestsTypes'

interface Props {
    canEdit: boolean
}

export default function ExternalRetypingTab({ canEdit }: Props) {
    const { message } = App.useApp()
    const [search, setSearch] = useState('')
    const [target, setTarget] = useState<ExternalPendingRetypingItem | null>(null)
    const [aboForward, setAboForward] = useState<AboType | null>(null)
    const [aboReverse, setAboReverse] = useState<AboType | null>(null)
    const [rh, setRh] = useState<RhValue | null>(null)
    const [weakD, setWeakD] = useState<TestResultValue | null>(null)
    const [notes, setNotes] = useState('')

    const query = useExternalPendingRetyping(
        { search: search.trim() || undefined, pageNumber: 1, pageSize: 50 },
        { refetchInterval: 30_000 },
    )
    const confirmM = useConfirmExternalBloodGroup()

    const openModal = (item: ExternalPendingRetypingItem) => {
        setTarget(item)
        setAboForward(null)
        setAboReverse(null)
        setRh(null)
        setWeakD(null)
        setNotes('')
    }

    const aboMismatch = aboForward !== null && aboReverse !== null && aboForward !== aboReverse
    const needsWeakD = rh === 'NEGATIVE'
    const effectiveRh: RhValue | null = rh === 'NEGATIVE' && weakD === 'POSITIVE' ? 'POSITIVE' : rh
    const formReady =
        aboForward !== null &&
        aboReverse !== null &&
        !aboMismatch &&
        effectiveRh !== null &&
        (!needsWeakD || weakD !== null)
    const previewGroup = formReady && aboForward && effectiveRh ? formatGroup(aboForward, effectiveRh) : null
    const matchesLabel = Boolean(target && previewGroup && previewGroup === target.labelBloodGroup && weakD !== 'GRAYZONE')

    const handleSubmit = async () => {
        if (!target || !formReady || !aboForward || !aboReverse || !rh) return
        try {
            const res = await confirmM.mutateAsync({
                bagId: target.bagId,
                body: {
                    aboForward,
                    aboReverse,
                    confirmedRhFactor: rh,
                    weakDResult: needsWeakD ? weakD : undefined,
                    notes: notes.trim() || undefined,
                },
            })
            if (res.matched) {
                message.success(res.message)
            } else {
                message.warning(res.message)
            }
            setTarget(null)
        } catch (err) {
            message.error(parseApiError(err).message)
        }
    }

    return (
        <SectionCard
            title={`Túi máu nguồn ngoài chờ định nhóm xác nhận lại (${query.data?.totalCount ?? 0})`}
            subtitle="Đối chiếu định nhóm ABO 2 phương pháp và Rh so với nhãn gốc của đơn vị cung cấp trước khi cho phép nhập kho an toàn."
            extra={
                <div style={{ display: 'flex', gap: 8 }}>
                    <Input.Search
                        allowClear
                        placeholder="Tìm mã túi, mã DIN hoặc đơn vị..."
                        style={{ width: 250 }}
                        value={search}
                        onChange={(e) => setSearch(e.target.value)}
                    />
                    <Button
                        icon={<ReloadOutlined spin={query.isFetching} />}
                        onClick={() => void query.refetch()}
                    >
                        Làm mới
                    </Button>
                </div>
            }
        >
            <Table<ExternalPendingRetypingItem>
                size="small"
                rowKey="bagId"
                loading={query.isLoading}
                dataSource={query.data?.items ?? []}
                pagination={{ pageSize: 10, hideOnSinglePage: true }}
                locale={{
                    emptyText: (
                        <Empty
                            image={Empty.PRESENTED_IMAGE_SIMPLE}
                            description="Hiện không có túi máu nguồn ngoài nào chờ định nhóm xác nhận lại."
                        />
                    ),
                }}
                columns={[
                    {
                        title: 'Mã túi / Đơn vị cung cấp',
                        key: 'bag',
                        render: (_, r) => (
                            <div>
                                <div className="inv-mono" style={{ fontWeight: 700 }}>{r.barcode}</div>
                                <div style={{ fontSize: 12, color: 'var(--c-text-muted)' }}>
                                    {r.externalUnitName} - Mã gốc: <b>{r.externalCode}</b>
                                    {r.externalDin ? ` - DIN: ${r.externalDin}` : ''}
                                </div>
                            </div>
                        ),
                    },
                    {
                        title: 'Chế phẩm / Thể tích',
                        key: 'comp',
                        render: (_, r) => (
                            <div>
                                <div style={{ fontWeight: 600 }}>{r.componentTypeName}</div>
                                <div style={{ fontSize: 12, color: 'var(--c-text-muted)' }}>
                                    {r.volumeMl} ml
                                    {r.receivedTemperature != null ? ` - Nhiệt nhận: ${r.receivedTemperature}°C` : ''}
                                </div>
                            </div>
                        ),
                    },
                    {
                        title: 'Nhóm máu nhãn gốc',
                        dataIndex: 'labelBloodGroup',
                        width: 145,
                        align: 'center',
                        render: (g: string) => <BloodGroupTag value={g} size="sm" />,
                    },
                    {
                        title: 'Hạn sử dụng / Vị trí',
                        key: 'exp',
                        render: (_, r) => (
                            <div style={{ fontSize: 12 }}>
                                <div style={{ color: r.isExpired ? 'var(--c-danger)' : undefined }}>
                                    HSD: {fmtDateTime(r.expiredAt)}
                                    {r.isExpired && <StatusPill tone="danger">Hết hạn</StatusPill>}
                                </div>
                                <div style={{ color: 'var(--c-text-muted)' }}>{r.storageLocationName || '—'}</div>
                            </div>
                        ),
                    },
                    {
                        title: 'Thao tác',
                        key: 'act',
                        width: 170,
                        align: 'right',
                        render: (_, r) =>
                            canEdit ? (
                                <Button
                                    type="primary"
                                    size="small"
                                    disabled={r.isExpired}
                                    icon={<CheckCircleOutlined />}
                                    onClick={() => openModal(r)}
                                >
                                    Định nhóm xác nhận
                                </Button>
                            ) : (
                                <span style={{ fontSize: 12, color: 'var(--c-text-muted)' }}>Chỉ KTV Xét nghiệm</span>
                            ),
                    },
                ]}
            />

            <Modal
                open={target !== null}
                title={target ? `Định nhóm máu xác nhận lại túi ${target.barcode}` : ''}
                okText={previewGroup && !matchesLabel ? 'Ghi nhận lệch & Khóa túi' : 'Xác nhận kết quả'}
                cancelText="Đóng"
                width={620}
                style={{ top: 24, paddingBottom: 24 }}
                okButtonProps={{
                    loading: confirmM.isPending,
                    disabled: !formReady,
                    danger: Boolean(previewGroup && !matchesLabel),
                }}
                onCancel={() => setTarget(null)}
                onOk={() => void handleSubmit()}
                destroyOnHidden
            >
                {target && (
                    <div style={{ display: 'grid', gap: 14 }}>
                        <Alert
                            type="info"
                            showIcon
                            title={`Nhãn gốc đơn vị ngoài (${target.externalUnitName}): Nhóm máu ${target.labelBloodGroup} - ${target.componentTypeName} (${target.volumeMl} ml)`}
                            description={target.intakeInspectionNote ? `Ghi chú tiếp nhận: ${target.intakeInspectionNote}` : undefined}
                        />

                        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(3, minmax(0, 1fr))', gap: 10 }}>
                            <div>
                                <label style={{ display: 'block', fontSize: 12, fontWeight: 600, marginBottom: 4 }}>
                                    ABO Huyết thanh mẫu *
                                </label>
                                <Select
                                    style={{ width: '100%' }}
                                    placeholder="Chọn ABO..."
                                    options={ABO_OPTIONS}
                                    value={aboForward ?? undefined}
                                    onChange={setAboForward}
                                />
                            </div>
                            <div>
                                <label style={{ display: 'block', fontSize: 12, fontWeight: 600, marginBottom: 4 }}>
                                    ABO Hồng cầu mẫu *
                                </label>
                                <Select
                                    style={{ width: '100%' }}
                                    placeholder="Chọn ABO..."
                                    options={ABO_OPTIONS}
                                    value={aboReverse ?? undefined}
                                    onChange={setAboReverse}
                                />
                            </div>
                            <div>
                                <label style={{ display: 'block', fontSize: 12, fontWeight: 600, marginBottom: 4 }}>
                                    Yếu tố Rh *
                                </label>
                                <Select
                                    style={{ width: '100%' }}
                                    placeholder="Chọn Rh..."
                                    options={RH_OPTIONS}
                                    value={rh ?? undefined}
                                    onChange={(v) => {
                                        setRh(v)
                                        if (v !== 'NEGATIVE') setWeakD(null)
                                    }}
                                />
                            </div>
                        </div>

                        {needsWeakD && (
                            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 10, flexWrap: 'wrap' }}>
                                <span style={{ fontSize: 13, fontWeight: 600 }}>Xét nghiệm Weak D (bắt buộc khi Rh âm) *</span>
                                <Radio.Group
                                    optionType="button"
                                    buttonStyle="solid"
                                    options={WEAK_D_OPTIONS}
                                    value={weakD ?? undefined}
                                    onChange={(e) => setWeakD(e.target.value as TestResultValue)}
                                />
                            </div>
                        )}

                        {aboMismatch && (
                            <Alert
                                type="error"
                                showIcon
                                title={`Bất đồng 2 phương pháp ABO: ${aboForward} khác ${aboReverse}. Không thể lưu.`}
                            />
                        )}

                        {previewGroup && (
                            <Alert
                                type={matchesLabel ? 'success' : 'error'}
                                showIcon
                                icon={!matchesLabel ? <WarningOutlined /> : undefined}
                                title={
                                    matchesLabel
                                        ? `KHỚP NHÃN GỐC (${previewGroup}) — Túi sẽ chuyển sang Đạt xét nghiệm để sẵn sàng nhập kho an toàn.`
                                        : `LỆCH NHÃN GỐC (Định nhóm lại: ${previewGroup} ≠ Nhãn gốc: ${target.labelBloodGroup}) — Túi sẽ bị KHÓA CÁCH LY ngay lập tức!`
                                }
                            />
                        )}

                        <Input.TextArea
                            rows={2}
                            maxLength={500}
                            value={notes}
                            onChange={(e) => setNotes(e.target.value)}
                            placeholder="Ghi chú định nhóm xác nhận lại (nếu có)..."
                        />
                    </div>
                )}
            </Modal>
        </SectionCard>
    )
}
