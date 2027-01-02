import { useEffect, useMemo, useState } from 'react'
import { Alert, Button, Empty, Input, Pagination, Skeleton, Space, Table, Tabs, Tooltip, message } from 'antd'
import type { ColumnsType } from 'antd/es/table'
import {
    CheckCircleOutlined,
    ExperimentOutlined,
    PlusOutlined,
    ReloadOutlined,
    SearchOutlined,
    WarningOutlined,
} from '@ant-design/icons'
import { PERMISSIONS } from '@/config/permissions'
import { usePermission } from '@/features/auth/usePermission'
import { getIssuanceModeMeta, getStatusMeta, getStatusTone } from '@/features/clinical/format'
import { parseApiError } from '@/services/apiError'
import {
    BloodGroupTag,
    PageContainer,
    PageHeader,
    SectionCard,
    StatusPill,
    UrgencyTag,
} from '@/shared/components'
import { fmtDate, formatDateTime } from '@/shared/formatters/date'
import {
    useCrossmatchQueue,
    useCrossmatchWorkspace,
    useReceivePatientSample,
    useRecordCrossmatchTest,
    useRecordImmunohematologyTest,
} from '../crossmatchHooks'
import {
    getCrossmatchOverallMeta,
    getPhaseMeta,
    type CreatePatientSampleRequest,
    type CrossmatchAllocationItemDto,
    type CrossmatchQueueMode,
    type PatientBloodSampleDto,
    type PatientImmunohematologyTestDto,
    type RecordCrossmatchTestRequest,
    type RecordImmunohematologyTestRequest,
} from '../crossmatchTypes'
import ReceiveSampleModal from '../components/crossmatch/ReceiveSampleModal'
import ImmunohematologyModal from '../components/crossmatch/ImmunohematologyModal'
import RecordCrossmatchModal from '../components/crossmatch/RecordCrossmatchModal'
import './CoordinationQueuePage.css'

const PAGE_SIZE = 10

export default function CrossmatchPage() {
    const { can } = usePermission()
    const canEditLab = can(PERMISSIONS.LAB_EDIT)

    const [mode, setMode] = useState<CrossmatchQueueMode>('active')
    const [search, setSearch] = useState('')
    const [pageNumber, setPageNumber] = useState(1)
    const [selectedRequestId, setSelectedRequestId] = useState<string | null>(null)

    const [sampleModalOpen, setSampleModalOpen] = useState(false)
    const [immunoModalOpen, setImmunoModalOpen] = useState(false)
    const [editingAllocation, setEditingAllocation] = useState<CrossmatchAllocationItemDto | null>(null)

    const { data: queueData, isLoading: queueLoading, isFetching: queueFetching, refetch: refetchQueue } =
        useCrossmatchQueue({
            mode,
            search: search.trim() || undefined,
            pageNumber,
            pageSize: PAGE_SIZE,
        })

    const { data: retroCountData } = useCrossmatchQueue({
        mode: 'retrospective',
        pageNumber: 1,
        pageSize: 1,
    })

    const {
        data: workspace,
        isLoading: workspaceLoading,
        isFetching: workspaceFetching,
        refetch: refetchWorkspace,
    } = useCrossmatchWorkspace(selectedRequestId)

    const receiveSample = useReceivePatientSample()
    const recordImmuno = useRecordImmunohematologyTest()
    const recordCrossmatch = useRecordCrossmatchTest()

    useEffect(() => {
        const items = queueData?.items ?? []
        if (items.length === 0) {
            return
        }
        if (!selectedRequestId || !items.some((i) => i.requestId === selectedRequestId)) {
            setSelectedRequestId(items[0].requestId)
        }
    }, [queueData, selectedRequestId])

    const validSamples = useMemo(
        () => (workspace?.samples ?? []).filter((s) => s.isAcceptable && !s.isExpired),
        [workspace],
    )

    const latestImmuno = workspace?.immunohematologyTests[0] ?? null
    const hasUnresolvedDiscrepancy = Boolean(
        latestImmuno && latestImmuno.hasHistoricalDiscrepancy && !latestImmuno.isHistoricalDiscrepancyResolved,
    )
    const canRunCrossmatch = validSamples.length > 0 && Boolean(latestImmuno) && !hasUnresolvedDiscrepancy

    const handleReceiveSample = async (body: CreatePatientSampleRequest) => {
        try {
            const res = await receiveSample.mutateAsync(body)
            message.success(
                res.isAcceptable
                    ? `Đã tiếp nhận ống mẫu ${res.sampleCode} thành công.`
                    : `Đã ghi nhận từ chối ống mẫu ${res.sampleCode}.`,
            )
            setSampleModalOpen(false)
        } catch (e) {
            message.error(parseApiError(e).message)
        }
    }

    const handleRecordImmuno = async (body: RecordImmunohematologyTestRequest) => {
        try {
            const res = await recordImmuno.mutateAsync(body)
            if (res.hasHistoricalDiscrepancy && !res.isHistoricalDiscrepancyResolved) {
                message.warning(
                    `Cảnh báo bất đồng nhóm máu (${res.confirmedBloodGroup}). Hệ thống đã chặn phản ứng chéo chờ kiểm tra lại!`,
                )
            } else {
                message.success(`Đã lưu kết quả định nhóm ${res.confirmedBloodGroup} và sàng lọc kháng thể bất thường.`)
            }
            setImmunoModalOpen(false)
        } catch (e) {
            message.error(parseApiError(e).message)
        }
    }

    const handleRecordCrossmatch = async (body: RecordCrossmatchTestRequest) => {
        try {
            const res = await recordCrossmatch.mutateAsync(body)
            if (res.overallResult === 'INCOMPATIBLE') {
                message.error(
                    res.isRetrospective
                        ? `BÁO ĐỘNG ĐỎ: Túi ${res.bagBarcode} KHÔNG HÒA HỢP hồi cứu — đã phát cảnh báo khẩn cấp dừng truyền!`
                        : `Túi ${res.bagBarcode} KHÔNG HÒA HỢP — đã chặn xuất kho túi này.`,
                )
            } else {
                message.success(`Đã lưu kết quả phản ứng chéo cho túi ${res.bagBarcode}: ${res.overallResultText}.`)
            }
            setEditingAllocation(null)
        } catch (e) {
            message.error(parseApiError(e).message)
        }
    }

    const sampleColumns: ColumnsType<PatientBloodSampleDto> = [
        {
            title: 'Mã ống mẫu',
            dataIndex: 'sampleCode',
            key: 'sampleCode',
            render: (code: string) => <code className="text-mono" style={{ fontWeight: 600 }}>{code}</code>,
        },
        {
            title: 'Lấy mẫu / Tiếp nhận',
            key: 'times',
            render: (_, s) => (
                <div style={{ fontSize: 'var(--text-xs)' }}>
                    <div>Lấy mẫu: <strong>{formatDateTime(s.collectedAt)}</strong></div>
                    <div style={{ color: 'var(--c-text-muted)' }}>
                        Nhận lúc: {formatDateTime(s.receivedAt)} ({s.receivedByName || 'KTV'})
                    </div>
                </div>
            ),
        },
        {
            title: 'Hạn hiệu lực / Lưu 7 ngày',
            key: 'expiry',
            render: (_, s) => (
                <div style={{ fontSize: 'var(--text-xs)' }}>
                    <div>
                        {s.expiresAt ? (
                            <>
                                Hạn 72 giờ:{' '}
                                <strong style={{ color: s.isExpired ? 'var(--c-danger)' : 'var(--c-text)' }}>
                                    {formatDateTime(s.expiresAt)}
                                </strong>
                            </>
                        ) : (
                            <span style={{ color: 'var(--c-text-muted)' }}>Hiệu lực trong 7 ngày</span>
                        )}
                    </div>
                    <div style={{ color: 'var(--c-text-muted)' }}>
                        Lưu đến: {formatDateTime(s.retentionUntil)}
                        {s.storageLocationNote ? ` - ${s.storageLocationNote}` : ''}
                    </div>
                </div>
            ),
        },
        {
            title: 'Tình trạng',
            key: 'status',
            render: (_, s) => (
                <div style={{ display: 'flex', flexDirection: 'column', gap: 4, alignItems: 'flex-start' }}>
                    {!s.isAcceptable ? (
                        <StatusPill tone="danger">{s.conditionText}</StatusPill>
                    ) : s.isExpired ? (
                        <StatusPill tone="danger">Đã hết hạn hiệu lực</StatusPill>
                    ) : (
                        <StatusPill tone="success">Đạt tiêu chuẩn</StatusPill>
                    )}
                    {s.rejectionNotes && (
                        <small style={{ color: 'var(--c-danger)' }}>{s.rejectionNotes}</small>
                    )}
                </div>
            ),
        },
    ]

    const immunoColumns: ColumnsType<PatientImmunohematologyTestDto> = [
        {
            title: 'Ống mẫu',
            dataIndex: 'sampleCode',
            key: 'sampleCode',
            render: (v: string) => <code className="text-mono">{v}</code>,
        },
        {
            title: 'Định nhóm ABO (2 PP) & Rh',
            key: 'group',
            render: (_, t) => (
                <Space size={8}>
                    <BloodGroupTag value={t.confirmedBloodGroup} size="sm" />
                    <span style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                        Hồng cầu mẫu: {t.aboForward} - Huyết thanh mẫu: {t.aboReverse}
                    </span>
                </Space>
            ),
        },
        {
            title: 'Sàng lọc KTBT',
            key: 'antibody',
            render: (_, t) => (
                <div style={{ display: 'flex', flexDirection: 'column', gap: 2, alignItems: 'flex-start' }}>
                    <StatusPill
                        tone={
                            t.antibodyScreenResult === 'NEGATIVE'
                                ? 'success'
                                : t.antibodyScreenResult === 'GRAYZONE'
                                  ? 'warning'
                                  : 'danger'
                        }
                        dot={false}
                    >
                        {t.antibodyScreenResultText}
                    </StatusPill>
                    {t.antibodyDetails && <small>{t.antibodyDetails}</small>}
                </div>
            ),
        },
        {
            title: 'Đối chiếu lịch sử / KTV',
            key: 'discrepancy',
            render: (_, t) => (
                <div style={{ fontSize: 'var(--text-xs)' }}>
                    {t.hasHistoricalDiscrepancy ? (
                        t.isHistoricalDiscrepancyResolved ? (
                            <StatusPill tone="warning" dot={false}>Đã xác minh bất đồng</StatusPill>
                        ) : (
                            <StatusPill tone="danger">Bất đồng chưa xử lý</StatusPill>
                        )
                    ) : (
                        <StatusPill tone="success" dot={false}>Khớp hồ sơ</StatusPill>
                    )}
                    <div style={{ color: 'var(--c-text-muted)', marginTop: 2 }}>
                        {t.performedByName || 'KTV'} - {formatDateTime(t.performedAt)}
                    </div>
                </div>
            ),
        },
    ]

    const allocationColumns: ColumnsType<CrossmatchAllocationItemDto> = [
        {
            title: 'Túi máu',
            key: 'bag',
            render: (_, row) => (
                <div>
                    <code className="text-mono" style={{ fontWeight: 700 }}>{row.barcode}</code>
                    <div style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>
                        <BloodGroupTag value={row.bagBloodGroup} size="sm" /> {row.componentName} ({row.volumeMl} ml)
                    </div>
                </div>
            ),
        },
        {
            title: '3 môi trường & Tự chứng',
            key: 'phases',
            render: (_, row) => {
                const cm = row.latestCrossmatch
                if (!cm) {
                    return <span style={{ color: 'var(--c-text-muted)', fontSize: 'var(--text-xs)' }}>Chưa làm phản ứng chéo</span>
                }
                const phases = [
                    { label: '22°C', res: cm.saline22CResult },
                    { label: '37°C', res: cm.incubation37CResult },
                    { label: 'AHG', res: cm.ahgGelcardResult },
                    { label: 'Tự chứng', res: cm.autoControlResult },
                ]
                return (
                    <div style={{ display: 'flex', flexWrap: 'wrap', gap: 4 }}>
                        {phases.map((p) => {
                            const meta = getPhaseMeta(p.res)
                            return (
                                <StatusPill key={p.label} tone={meta.tone} dot={false}>
                                    {p.label}: {meta.label}
                                </StatusPill>
                            )
                        })}
                    </div>
                )
            },
        },
        {
            title: 'Kết luận / Xuất kho',
            key: 'overall',
            render: (_, row) => {
                const meta = getCrossmatchOverallMeta(row.latestCrossmatch?.overallResult)
                return (
                    <div style={{ display: 'flex', flexDirection: 'column', gap: 4, alignItems: 'flex-start' }}>
                        <StatusPill tone={meta.tone}>{row.latestCrossmatch?.overallResultText || meta.label}</StatusPill>
                        {row.latestCrossmatch?.isRetrospective && (
                            <StatusPill tone="purple" dot={false}>Hòa hợp hồi cứu</StatusPill>
                        )}
                        {row.latestCrossmatch?.segmentRetentionUntil && (
                            <small style={{ color: 'var(--c-text-muted)' }}>
                                Lưu dây túi đến: {formatDateTime(row.latestCrossmatch.segmentRetentionUntil)}
                            </small>
                        )}
                        {!row.canDispatchNow && row.dispatchBlockReason && (
                            <small style={{ color: 'var(--c-danger)' }}>{row.dispatchBlockReason}</small>
                        )}
                    </div>
                )
            },
        },
        ...(canEditLab
            ? [
                  {
                      title: 'Thao tác',
                      key: 'action',
                      align: 'right' as const,
                      width: 150,
                      render: (_: unknown, row: CrossmatchAllocationItemDto) => (
                          <Tooltip
                              title={
                                  !canRunCrossmatch
                                      ? 'Cần tiếp nhận mẫu đạt chuẩn còn hạn và hoàn tất định nhóm 2 phương pháp trước.'
                                      : undefined
                              }
                          >
                              <Button
                                  size="small"
                                  type={row.latestCrossmatch?.overallResult === 'COMPATIBLE' ? 'default' : 'primary'}
                                  icon={<ExperimentOutlined />}
                                  disabled={!canRunCrossmatch}
                                  onClick={() => setEditingAllocation(row)}
                              >
                                  {row.latestCrossmatch ? 'Cập nhật' : 'Nhập kết quả'}
                              </Button>
                          </Tooltip>
                      ),
                  },
              ]
            : []),
    ]

    const retroCount = retroCountData?.totalCount ?? 0

    return (
        <PageContainer>
            <PageHeader
                breadcrumb={[{ title: 'Túi máu & Kho' }, { title: 'Xét nghiệm hòa hợp' }]}
                title="Xét nghiệm hòa hợp tiền truyền máu"
                subtitle="Tiếp nhận ống mẫu bệnh nhân (hạn 72 giờ / lưu 7 ngày), định nhóm 2 phương pháp, sàng lọc kháng thể bất thường và phản ứng chéo 3 môi trường."
                extra={
                    <Button
                        icon={<ReloadOutlined />}
                        loading={queueFetching || workspaceFetching}
                        onClick={() => {
                            void refetchQueue()
                            if (selectedRequestId) void refetchWorkspace()
                        }}
                    >
                        Làm mới
                    </Button>
                }
            />

            {!canEditLab && (
                <Alert
                    type="info"
                    showIcon
                    style={{ marginBottom: 16 }}
                    title="Chế độ chỉ xem kết quả hòa hợp"
                    description="Theo nguyên tắc phân vai chuyên môn, chỉ Kỹ thuật viên phòng Xét nghiệm mới có quyền tiếp nhận ống mẫu, nhập kết quả định nhóm và phản ứng chéo 3 môi trường."
                />
            )}

            <Tabs
                activeKey={mode}
                onChange={(k) => {
                    setMode(k as CrossmatchQueueMode)
                    setPageNumber(1)
                }}
                items={[
                    { key: 'active', label: 'Hàng chờ hòa hợp tiền truyền máu' },
                    {
                        key: 'retrospective',
                        label: (
                            <span>
                                Truy đuổi hòa hợp hồi cứu{' '}
                                {retroCount > 0 && (
                                    <StatusPill tone="danger" dot={false}>
                                        {retroCount}
                                    </StatusPill>
                                )}
                            </span>
                        ),
                    },
                    { key: 'all', label: 'Tất cả phiếu đã gửi' },
                ]}
            />

            <div className="coordination-split-layout" style={{ marginTop: 12 }}>
                {/* Danh sách phiếu bên trái */}
                <div className="queue-list-card">
                    <div className="queue-list-header">
                        <h2 className="queue-list-title">Phiếu yêu cầu ({queueData?.totalCount ?? 0})</h2>
                    </div>

                    <Input
                        placeholder="Tìm mã phiếu, mã hoặc tên bệnh nhân..."
                        prefix={<SearchOutlined style={{ color: 'var(--c-text-subtle)' }} />}
                        allowClear
                        value={search}
                        onChange={(e) => {
                            setSearch(e.target.value)
                            setPageNumber(1)
                        }}
                        className="queue-search-input"
                    />

                    {queueLoading && !queueData && <Skeleton active paragraph={{ rows: 5 }} />}

                    {!queueLoading && (queueData?.items.length ?? 0) === 0 && (
                        <Empty
                            description="Không có phiếu yêu cầu nào trong danh sách này."
                            image={Empty.PRESENTED_IMAGE_SIMPLE}
                        />
                    )}

                    {(queueData?.items.length ?? 0) > 0 && (
                        <div className="queue-items-container">
                            {queueData!.items.map((item) => {
                                const isSelected = selectedRequestId === item.requestId
                                return (
                                    <div
                                        key={item.requestId}
                                        className={`queue-item-card ${isSelected ? 'is-selected' : ''} ${
                                            item.urgencyLevel === 'EMERGENCY'
                                                ? 'is-emergency'
                                                : item.urgencyLevel === 'URGENT'
                                                  ? 'is-urgent'
                                                  : ''
                                        }`}
                                        onClick={() => setSelectedRequestId(item.requestId)}
                                    >
                                        <div className="queue-item-top">
                                            <div>
                                                <div className="queue-item-code">{item.requestCode}</div>
                                                <div className="queue-item-dept">
                                                    {item.departmentName || 'Khoa lâm sàng'}
                                                </div>
                                            </div>
                                            <div style={{ display: 'flex', gap: 4, flexWrap: 'wrap', justifyContent: 'flex-end' }}>
                                                <BloodGroupTag value={item.patientBloodGroupDisplay} size="sm" />
                                                <UrgencyTag level={item.urgencyLevel} />
                                            </div>
                                        </div>

                                        <div className="queue-item-patient">
                                            {item.patientName} ({item.patientCode})
                                        </div>

                                        <div style={{ display: 'flex', flexWrap: 'wrap', gap: 4, marginTop: 6 }}>
                                            {item.issuanceMode !== 'FULL_CROSSMATCH' && (
                                                <StatusPill tone={getIssuanceModeMeta(item.issuanceMode).tone} dot={false}>
                                                    {getIssuanceModeMeta(item.issuanceMode).shortLabel}
                                                </StatusPill>
                                            )}
                                            <StatusPill tone={item.hasValidSample ? 'success' : 'warning'} dot={false}>
                                                {item.hasValidSample ? 'Đã có mẫu' : 'Chưa có mẫu'}
                                            </StatusPill>
                                            {item.hasUnresolvedDiscrepancy && (
                                                <StatusPill tone="danger" dot={false}>Bất đồng nhóm máu</StatusPill>
                                            )}
                                            <StatusPill
                                                tone={
                                                    item.incompatibleBagsCount > 0
                                                        ? 'danger'
                                                        : item.totalAllocatedBags > 0 &&
                                                            item.compatibleBagsCount === item.totalAllocatedBags
                                                          ? 'success'
                                                          : 'info'
                                                }
                                                dot={false}
                                            >
                                                Hòa hợp: {item.compatibleBagsCount}/{item.totalAllocatedBags} túi
                                            </StatusPill>
                                        </div>
                                    </div>
                                )
                            })}
                        </div>
                    )}

                    {queueData && queueData.totalCount > PAGE_SIZE && (
                        <div style={{ display: 'flex', justifyContent: 'center', paddingTop: 8 }}>
                            <Pagination
                                size="small"
                                current={pageNumber}
                                pageSize={PAGE_SIZE}
                                total={queueData.totalCount}
                                showSizeChanger={false}
                                onChange={setPageNumber}
                            />
                        </div>
                    )}
                </div>

                {/* Không gian làm việc 3 bước bên phải */}
                <div className="queue-workspace-card">
                    {!selectedRequestId ? (
                        <Empty
                            description="Chọn một phiếu yêu cầu bên trái để thực hiện xét nghiệm hòa hợp."
                            image={Empty.PRESENTED_IMAGE_SIMPLE}
                        />
                    ) : workspaceLoading || !workspace ? (
                        <Skeleton active paragraph={{ rows: 10 }} />
                    ) : (
                        <div style={{ display: 'grid', gap: 16 }}>
                            {/* Header phiếu */}
                            <div className="detail-header-panel">
                                <div className="detail-dept-tag">
                                    {workspace.departmentName || 'Khoa lâm sàng'} - BS {workspace.doctorName || '—'}
                                </div>
                                <div className="detail-code-row" style={{ flexWrap: 'wrap' }}>
                                    <span className="detail-request-code">{workspace.requestCode}</span>
                                    <UrgencyTag level={workspace.urgencyLevel} />
                                    <StatusPill tone={getStatusTone(workspace.requestStatus)}>
                                        {getStatusMeta(workspace.requestStatus).label}
                                    </StatusPill>
                                    <StatusPill tone={getIssuanceModeMeta(workspace.issuanceMode).tone} dot={false}>
                                        {workspace.issuanceModeText}
                                    </StatusPill>
                                </div>
                                <div className="detail-patient-summary">
                                    <strong>{workspace.patientName}</strong> ({workspace.patientCode})
                                    {workspace.patientGender ? ` - ${workspace.patientGender}` : ''}
                                    {workspace.patientDateOfBirth ? ` - ${fmtDate(workspace.patientDateOfBirth)}` : ''} - Nhóm máu phiếu:{' '}
                                    <strong>{workspace.patientBloodGroupDisplay}</strong>
                                    {workspace.patientHistoricalBloodGroup
                                        ? ` - Lịch sử khẳng định: ${workspace.patientHistoricalBloodGroup}`
                                        : ' - Chưa có lịch sử nhóm máu khẳng định'}
                                </div>
                                {(workspace.hasRecentTransfusionOrPregnancy || workspace.patientHasIrregularAntibody) && (
                                    <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6, marginTop: 8 }}>
                                        {workspace.hasRecentTransfusionOrPregnancy && (
                                            <StatusPill tone="warning" dot={false}>
                                                Truyền máu / mang thai trong 3 tháng (hạn mẫu 72 giờ)
                                            </StatusPill>
                                        )}
                                        {workspace.patientHasIrregularAntibody && (
                                            <StatusPill tone="danger" dot={false}>
                                                <WarningOutlined /> Bệnh nhân có tiền sử kháng thể bất thường
                                            </StatusPill>
                                        )}
                                    </div>
                                )}
                            </div>

                            {hasUnresolvedDiscrepancy && (
                                <Alert
                                    type="error"
                                    showIcon
                                    title="CHẶN CỨNG: Phát hiện bất đồng nhóm máu với hồ sơ lịch sử bệnh nhân!"
                                    description="Hệ thống tạm chặn ghi nhận phản ứng chéo 3 môi trường. Vui lòng kiểm tra lại định danh bệnh nhân, lấy mẫu đối chứng và thực hiện định nhóm xác minh xử lý bất đồng ở Bước 2."
                                />
                            )}

                            {/* Bước 1: Tiếp nhận mẫu máu bệnh nhân */}
                            <SectionCard
                                title="1. Ống mẫu máu bệnh nhân (hạn 72 giờ / lưu đối chứng 7 ngày)"
                                extra={
                                    canEditLab && (
                                        <Button
                                            type="primary"
                                            size="small"
                                            icon={<PlusOutlined />}
                                            onClick={() => setSampleModalOpen(true)}
                                        >
                                            Tiếp nhận ống mẫu
                                        </Button>
                                    )
                                }
                            >
                                <Table<PatientBloodSampleDto>
                                    size="small"
                                    rowKey="sampleId"
                                    pagination={false}
                                    dataSource={workspace.samples}
                                    columns={sampleColumns}
                                    locale={{ emptyText: 'Chưa tiếp nhận ống mẫu máu nào cho bệnh nhân này.' }}
                                />
                            </SectionCard>

                            {/* Bước 2: Định nhóm 2 PP & Sàng lọc KTBT */}
                            <SectionCard
                                title="2. Định nhóm máu 2 phương pháp & Sàng lọc kháng thể bất thường"
                                extra={
                                    canEditLab && (
                                        <Tooltip
                                            title={
                                                validSamples.length === 0
                                                    ? 'Cần tiếp nhận ít nhất 1 ống mẫu đạt chuẩn còn hiệu lực ở Bước 1.'
                                                    : undefined
                                            }
                                        >
                                            <Button
                                                type={latestImmuno && !hasUnresolvedDiscrepancy ? 'default' : 'primary'}
                                                size="small"
                                                icon={<CheckCircleOutlined />}
                                                disabled={validSamples.length === 0}
                                                onClick={() => setImmunoModalOpen(true)}
                                            >
                                                {latestImmuno ? 'Ghi nhận lần định nhóm mới' : 'Nhập định nhóm & KTBT'}
                                            </Button>
                                        </Tooltip>
                                    )
                                }
                            >
                                <Table<PatientImmunohematologyTestDto>
                                    size="small"
                                    rowKey="testId"
                                    pagination={false}
                                    dataSource={workspace.immunohematologyTests}
                                    columns={immunoColumns}
                                    locale={{ emptyText: 'Chưa có kết quả định nhóm 2 phương pháp & sàng lọc kháng thể bất thường.' }}
                                />
                            </SectionCard>

                            {/* Bước 3: Phản ứng chéo 3 môi trường theo từng túi máu */}
                            <SectionCard title="3. Phản ứng chéo 3 môi trường cho từng túi máu giữ chỗ / đã xuất">
                                {workspace.allocations.length === 0 ? (
                                    <Alert
                                        type="info"
                                        showIcon
                                        title="Chưa có túi máu giữ chỗ cho phiếu này"
                                        description="KTV Kho cần chọn và giữ chỗ túi máu ở màn Hàng đợi yêu cầu trước khi thực hiện phản ứng chéo theo từng túi."
                                    />
                                ) : (
                                    <Table<CrossmatchAllocationItemDto>
                                        size="small"
                                        rowKey="allocationId"
                                        pagination={false}
                                        dataSource={workspace.allocations}
                                        columns={allocationColumns}
                                    />
                                )}
                            </SectionCard>
                        </div>
                    )}
                </div>
            </div>

            {workspace && (
                <>
                    <ReceiveSampleModal
                        open={sampleModalOpen}
                        requestId={workspace.requestId}
                        requestCode={workspace.requestCode}
                        patientName={workspace.patientName}
                        defaultHasRecent={workspace.hasRecentTransfusionOrPregnancy}
                        submitting={receiveSample.isPending}
                        onClose={() => setSampleModalOpen(false)}
                        onSubmit={handleReceiveSample}
                    />

                    <ImmunohematologyModal
                        open={immunoModalOpen}
                        requestId={workspace.requestId}
                        requestCode={workspace.requestCode}
                        patientName={workspace.patientName}
                        historicalBloodGroup={workspace.patientHistoricalBloodGroup}
                        validSamples={validSamples}
                        submitting={recordImmuno.isPending}
                        onClose={() => setImmunoModalOpen(false)}
                        onSubmit={handleRecordImmuno}
                    />

                    <RecordCrossmatchModal
                        allocation={editingAllocation}
                        validSamples={validSamples}
                        submitting={recordCrossmatch.isPending}
                        onClose={() => setEditingAllocation(null)}
                        onSubmit={handleRecordCrossmatch}
                    />
                </>
            )}
        </PageContainer>
    )
}
