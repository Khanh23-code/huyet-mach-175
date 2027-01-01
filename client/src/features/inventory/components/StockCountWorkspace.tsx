import { useMemo, useState } from 'react'
import { Alert, App, Button, Empty, Input, Modal, Popconfirm, Skeleton, Table } from 'antd'
import {
    BarcodeOutlined,
    CheckCircleOutlined,
    CloseCircleOutlined,
    CloseOutlined,
    DeleteOutlined,
    ScanOutlined,
} from '@ant-design/icons'
import { parseApiError } from '@/services/apiError'
import { BloodGroupTag, SectionCard, StatusPill, type StatusPillTone } from '@/shared/components'
import { formatDateTime } from '@/shared/formatters/date'
import {
    useCancelStockCount,
    useCompleteStockCount,
    useRemoveStockCountItem,
    useScanStockCountBarcode,
    useStockCountDetail,
} from '../stockHooks'
import type { StockCountItem, StockCountItemMatchStatus } from '../stockTypes'

interface Props {
    stockCountId: string
    canEdit: boolean
    onCloseView: () => void
}

type FilterKey = 'ALL' | StockCountItemMatchStatus

const MATCH_META: Record<StockCountItemMatchStatus, { label: string; tone: StatusPillTone }> = {
    MATCHED: { label: 'Khớp vị trí', tone: 'success' },
    MISSING: { label: 'Chưa thấy (Thiếu)', tone: 'warning' },
    WRONG_LOCATION: { label: 'Cất nhầm tủ', tone: 'danger' },
    UNEXPECTED: { label: 'Ngoài danh sách', tone: 'danger' },
}

export default function StockCountWorkspace({ stockCountId, canEdit, onCloseView }: Props) {
    const { message } = App.useApp()
    const [barcodeInput, setBarcodeInput] = useState('')
    const [filter, setFilter] = useState<FilterKey>('ALL')
    const [lastScanAlert, setLastScanAlert] = useState<{
        tone: 'success' | 'warning' | 'error'
        text: string
    } | null>(null)
    const [completeModalOpen, setCompleteModalOpen] = useState(false)
    const [closingNote, setClosingNote] = useState('')

    const detailQuery = useStockCountDetail(stockCountId)
    const scanM = useScanStockCountBarcode()
    const removeM = useRemoveStockCountItem()
    const completeM = useCompleteStockCount()
    const cancelM = useCancelStockCount()

    const session = detailQuery.data
    const isInProgress = session?.status === 'IN_PROGRESS'
    const editable = Boolean(canEdit && isInProgress)

    const filteredItems = useMemo(() => {
        const all = session?.items ?? []
        if (filter === 'ALL') return all
        return all.filter((i) => i.matchStatus === filter)
    }, [session, filter])

    const handleScan = async (overrideCode?: string) => {
        const code = (overrideCode ?? barcodeInput).trim()
        if (!code || !session) return
        try {
            const res = await scanM.mutateAsync({
                stockCountId: session.stockCountId,
                body: { barcode: code },
            })
            const status = res.scannedItem.matchStatus
            const tone = status === 'MATCHED' ? 'success' : status === 'WRONG_LOCATION' ? 'warning' : 'error'
            setLastScanAlert({ tone, text: res.message })
            if (status === 'MATCHED') {
                message.success(res.message)
            } else {
                message.warning(res.message)
            }
            setBarcodeInput('')
        } catch (err) {
            const msg = parseApiError(err).message
            setLastScanAlert({ tone: 'error', text: msg })
            message.error(msg)
        }
    }

    const handleRemoveItem = async (item: StockCountItem) => {
        if (!session) return
        try {
            const res = await removeM.mutateAsync({
                stockCountId: session.stockCountId,
                itemId: item.itemId,
            })
            setLastScanAlert(null)
            message.success(res.message || `Đã xóa dòng quét nhầm '${item.barcode}'.`)
        } catch (err) {
            message.error(parseApiError(err).message)
        }
    }

    const handleComplete = async () => {
        if (!session) return
        try {
            const res = await completeM.mutateAsync({
                stockCountId: session.stockCountId,
                body: { notes: closingNote.trim() || undefined },
            })
            message.success(res.message || `Đã chốt biên bản kiểm kê ${session.sessionCode}.`)
            setCompleteModalOpen(false)
            setClosingNote('')
        } catch (err) {
            message.error(parseApiError(err).message)
        }
    }

    const handleCancel = async () => {
        if (!session) return
        try {
            const res = await cancelM.mutateAsync({
                stockCountId: session.stockCountId,
                body: {},
            })
            message.success(res.message || `Đã hủy phiên kiểm kê ${session.sessionCode}.`)
        } catch (err) {
            message.error(parseApiError(err).message)
        }
    }

    if (!session) {
        return (
            <SectionCard title="Đang tải chi tiết phiên kiểm kê...">
                {detailQuery.isLoading ? (
                    <Skeleton active paragraph={{ rows: 5 }} />
                ) : (
                    <Empty description="Không tải được dữ liệu phiên kiểm kê." />
                )}
            </SectionCard>
        )
    }

    const statusBadge =
        session.status === 'IN_PROGRESS'
            ? { label: 'Đang kiểm kê', tone: 'info' as StatusPillTone }
            : session.status === 'COMPLETED'
              ? { label: 'Đã chốt biên bản', tone: 'success' as StatusPillTone }
              : { label: 'Đã hủy', tone: 'neutral' as StatusPillTone }

    return (
        <SectionCard
            title={
                <div style={{ display: 'flex', alignItems: 'center', gap: 10, flexWrap: 'wrap' }}>
                    <span className="inv-mono" style={{ fontWeight: 700 }}>{session.sessionCode}</span>
                    <span>- {session.locationName}</span>
                    <StatusPill tone={statusBadge.tone}>{statusBadge.label}</StatusPill>
                </div>
            }
            subtitle={`Mở bởi ${session.startedByName} lúc ${formatDateTime(session.startedAt)}${
                session.completedAt ? ` - Đóng lúc ${formatDateTime(session.completedAt)}` : ''
            }`}
            extra={
                <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                    {editable && (
                        <>
                            <Popconfirm
                                title={`Hủy phiên kiểm kê ${session.sessionCode}?`}
                                description="Phiên sẽ chuyển sang trạng thái Đã hủy và không thể quét thêm."
                                okText="Hủy phiên"
                                cancelText="Giữ lại"
                                okButtonProps={{ danger: true }}
                                onConfirm={() => void handleCancel()}
                            >
                                <Button danger icon={<CloseCircleOutlined />} loading={cancelM.isPending}>
                                    Hủy phiên
                                </Button>
                            </Popconfirm>
                            <Button
                                type="primary"
                                icon={<CheckCircleOutlined />}
                                onClick={() => {
                                    setClosingNote('')
                                    setCompleteModalOpen(true)
                                }}
                            >
                                Hoàn tất chốt biên bản
                            </Button>
                        </>
                    )}
                    <Button icon={<CloseOutlined />} onClick={onCloseView}>
                        Đóng khung xem
                    </Button>
                </div>
            }
        >
            <div style={{ display: 'grid', gap: 14 }}>
                <div
                    style={{
                        display: 'grid',
                        gridTemplateColumns: 'repeat(5, minmax(0, 1fr))',
                        gap: 10,
                    }}
                >
                    <div className="stk-card" style={{ padding: '10px 14px' }}>
                        <small>Dự kiến sổ kho</small>
                        <b>{session.expectedBagsCount}</b>
                    </div>
                    <div className="stk-card" style={{ padding: '10px 14px' }}>
                        <small>Khớp vị trí</small>
                        <b style={{ color: 'var(--c-success)' }}>{session.matchedBagsCount}</b>
                    </div>
                    <div className="stk-card" style={{ padding: '10px 14px' }}>
                        <small>Chưa thấy (Thiếu)</small>
                        <b style={{ color: session.missingBagsCount > 0 ? 'var(--c-warning)' : undefined }}>
                            {session.missingBagsCount}
                        </b>
                    </div>
                    <div className="stk-card" style={{ padding: '10px 14px' }}>
                        <small>Cất nhầm tủ</small>
                        <b style={{ color: session.wrongLocationBagsCount > 0 ? 'var(--c-danger)' : undefined }}>
                            {session.wrongLocationBagsCount}
                        </b>
                    </div>
                    <div className="stk-card" style={{ padding: '10px 14px' }}>
                        <small>Ngoài danh sách</small>
                        <b style={{ color: session.unexpectedBagsCount > 0 ? 'var(--c-danger)' : undefined }}>
                            {session.unexpectedBagsCount}
                        </b>
                    </div>
                </div>

                {editable && (
                    <div
                        style={{
                            display: 'flex',
                            gap: 10,
                            padding: 12,
                            borderRadius: 10,
                            border: '1px solid var(--c-border)',
                            background: 'var(--c-surface-muted)',
                            flexWrap: 'wrap',
                        }}
                    >
                        <Input
                            size="large"
                            style={{ flex: 1, minWidth: 260 }}
                            prefix={<BarcodeOutlined />}
                            placeholder="Quét hoặc nhập mã vạch túi máu thực tế trong tủ rồi nhấn Enter..."
                            value={barcodeInput}
                            onChange={(e) => setBarcodeInput(e.target.value)}
                            onPressEnter={() => void handleScan()}
                            allowClear
                            autoComplete="off"
                        />
                        <Button
                            type="primary"
                            size="large"
                            icon={<ScanOutlined />}
                            loading={scanM.isPending}
                            disabled={!barcodeInput.trim()}
                            onClick={() => void handleScan()}
                        >
                            Quét đối soát
                        </Button>
                    </div>
                )}

                {lastScanAlert && <Alert type={lastScanAlert.tone} showIcon title={lastScanAlert.text} />}

                {session.notes && (
                    <Alert type="info" showIcon title={`Ghi chú phiên: ${session.notes}`} />
                )}

                <div className="inv-source-filter" style={{ maxWidth: 640 }}>
                    {(
                        [
                            { key: 'ALL', label: `Tất cả (${session.items.length})` },
                            { key: 'MISSING', label: `Chưa thấy (${session.missingBagsCount})` },
                            { key: 'MATCHED', label: `Khớp (${session.matchedBagsCount})` },
                            { key: 'WRONG_LOCATION', label: `Nhầm tủ (${session.wrongLocationBagsCount})` },
                            { key: 'UNEXPECTED', label: `Ngoài DS (${session.unexpectedBagsCount})` },
                        ] as { key: FilterKey; label: string }[]
                    ).map((f) => (
                        <button
                            key={f.key}
                            type="button"
                            className={`inv-source-filter__btn${filter === f.key ? ' is-active' : ''}`}
                            onClick={() => setFilter(f.key)}
                        >
                            {f.label}
                        </button>
                    ))}
                </div>

                <Table<StockCountItem>
                    size="small"
                    rowKey="itemId"
                    loading={detailQuery.isFetching}
                    dataSource={filteredItems}
                    pagination={{ pageSize: 12, hideOnSinglePage: true }}
                    locale={{
                        emptyText: (
                            <Empty
                                image={Empty.PRESENTED_IMAGE_SIMPLE}
                                description="Không có túi máu nào trong nhóm lọc này."
                            />
                        ),
                    }}
                    columns={[
                        {
                            title: 'Mã túi máu',
                            dataIndex: 'barcode',
                            render: (v: string) => <span className="inv-mono" style={{ fontWeight: 700 }}>{v}</span>,
                        },
                        {
                            title: 'Nhóm / Chế phẩm',
                            key: 'meta',
                            render: (_, r) =>
                                r.bloodGroup ? (
                                    <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
                                        <BloodGroupTag value={r.bloodGroup} size="sm" />
                                        <span style={{ fontSize: 12 }}>
                                            {r.componentTypeName || '—'}
                                            {r.volumeMl ? ` (${r.volumeMl} ml)` : ''}
                                        </span>
                                    </div>
                                ) : (
                                    <span style={{ fontSize: 12, color: 'var(--c-text-muted)' }}>Không có trên hệ thống</span>
                                ),
                        },
                        {
                            title: 'Vị trí sổ kho',
                            dataIndex: 'expectedLocationName',
                            render: (v?: string | null) => v || '—',
                        },
                        {
                            title: 'Kết quả đối soát',
                            dataIndex: 'matchStatus',
                            width: 165,
                            render: (st: StockCountItemMatchStatus) => {
                                const m = MATCH_META[st]
                                return <StatusPill tone={m.tone}>{m.label}</StatusPill>
                            },
                        },
                        {
                            title: 'Quét lúc / Ghi chú',
                            key: 'note',
                            render: (_, r) => (
                                <div style={{ fontSize: 12 }}>
                                    {r.scannedAt && (
                                        <div>
                                            {formatDateTime(r.scannedAt)}
                                            {r.scannedByName ? ` - ${r.scannedByName}` : ''}
                                        </div>
                                    )}
                                    {r.notes && <div style={{ color: 'var(--c-text-muted)' }}>{r.notes}</div>}
                                    {!r.scannedAt && !r.notes && <span style={{ color: 'var(--c-text-muted)' }}>—</span>}
                                </div>
                            ),
                        },
                        ...(editable
                            ? [
                                  {
                                      title: '',
                                      key: 'quick',
                                      width: 115,
                                      align: 'right' as const,
                                      render: (_: unknown, r: StockCountItem) => {
                                          if (r.matchStatus === 'MISSING') {
                                              return (
                                                  <Button
                                                      size="small"
                                                      className="inv-pick-btn"
                                                      loading={scanM.isPending}
                                                      onClick={() => void handleScan(r.barcode)}
                                                  >
                                                      Quét nhanh
                                                  </Button>
                                              )
                                          }
                                          if (r.matchStatus === 'UNEXPECTED' || r.matchStatus === 'WRONG_LOCATION') {
                                              return (
                                                  <Popconfirm
                                                      title={`Xóa dòng quét nhầm '${r.barcode}'?`}
                                                      description="Chỉ xóa nếu bạn gõ hoặc quét nhầm mã trong lúc kiểm kê."
                                                      okText="Xóa"
                                                      cancelText="Hủy"
                                                      okButtonProps={{ danger: true }}
                                                      onConfirm={() => void handleRemoveItem(r)}
                                                  >
                                                      <Button
                                                          size="small"
                                                          danger
                                                          icon={<DeleteOutlined />}
                                                          loading={removeM.isPending}
                                                      >
                                                          Xóa
                                                      </Button>
                                                  </Popconfirm>
                                              )
                                          }
                                          return null
                                      },
                                  },
                              ]
                            : []),
                    ]}
                />
            </div>

            <Modal
                open={completeModalOpen}
                title={`Chốt biên bản kiểm kê ${session.sessionCode}`}
                okText="Xác nhận chốt biên bản"
                cancelText="Kiểm tra tiếp"
                style={{ top: 24, paddingBottom: 24 }}
                okButtonProps={{ loading: completeM.isPending }}
                onCancel={() => setCompleteModalOpen(false)}
                onOk={() => void handleComplete()}
                destroyOnHidden
            >
                <div style={{ display: 'grid', gap: 12 }}>
                    <Alert
                        type={
                            session.missingBagsCount > 0 ||
                            session.wrongLocationBagsCount > 0 ||
                            session.unexpectedBagsCount > 0
                                ? 'warning'
                                : 'success'
                        }
                        showIcon
                        title={`Tổng hợp đối soát: Khớp ${session.matchedBagsCount}/${session.expectedBagsCount} túi`}
                        description={`Chưa thấy (Thiếu): ${session.missingBagsCount} túi - Cất nhầm tủ: ${session.wrongLocationBagsCount} túi - Ngoài danh sách: ${session.unexpectedBagsCount} túi.`}
                    />
                    <div>
                        <label style={{ display: 'block', fontSize: 13, fontWeight: 600, marginBottom: 4 }}>
                            Ghi chú kết luận kiểm kê (tùy chọn)
                        </label>
                        <Input.TextArea
                            rows={3}
                            maxLength={500}
                            showCount
                            value={closingNote}
                            onChange={(e) => setClosingNote(e.target.value)}
                            placeholder="VD: Kiểm kê cuối ca ngày, đã đối chiếu xong toàn bộ các ngăn..."
                        />
                    </div>
                </div>
            </Modal>
        </SectionCard>
    )
}
