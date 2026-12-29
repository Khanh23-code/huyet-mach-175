import { useState } from 'react'
import { Alert, App, Button, Checkbox, Empty, Input, Modal, Table, Tooltip } from 'antd'
import { CheckCircleOutlined, ReloadOutlined, WarningOutlined } from '@ant-design/icons'
import { useCurrentUser } from '@/features/auth/useCurrentUser'
import { parseApiError } from '@/services/apiError'
import { BloodGroupTag, SectionCard, StatusPill } from '@/shared/components'
import { fmtDateTime } from '@/shared/formatters/date'
import { formatConclusionLabel, formatTestResultLabel } from '../labTestsFormat'
import { useApproveLabTest, usePendingLabApprovals } from '../labTestsHooks'
import type { LabTestResult } from '../labTestsTypes'

interface Props {
    canApprove: boolean
}

export default function LabApprovalTab({ canApprove }: Props) {
    const { message } = App.useApp()
    const { user } = useCurrentUser()
    const [search, setSearch] = useState('')
    const [target, setTarget] = useState<LabTestResult | null>(null)
    const [resolveDiscrepancy, setResolveDiscrepancy] = useState(false)
    const [notes, setNotes] = useState('')

    const query = usePendingLabApprovals(
        { search: search.trim() || undefined, pageNumber: 1, pageSize: 50 },
        { refetchInterval: 30_000 },
    )
    const approveM = useApproveLabTest()

    const rows = query.data?.items ?? []

    const openApprove = (row: LabTestResult) => {
        setTarget(row)
        setResolveDiscrepancy(false)
        setNotes('')
    }

    const handleConfirmApprove = async () => {
        if (!target) return
        if (target.hasBloodGroupDiscrepancy && target.overallConclusion === 'PASSED') {
            if (!resolveDiscrepancy) {
                message.warning('Vui lòng xác nhận đã kiểm tra lại dây túi trước khi duyệt giải quyết bất đồng.')
                return
            }
            if (!notes.trim()) {
                message.warning('Vui lòng nhập ghi chú thẩm định giải trình cho ca bất đồng nhóm máu.')
                return
            }
        }
        try {
            const res = await approveM.mutateAsync({
                testId: target.testId,
                body: {
                    resolveBloodGroupDiscrepancy: resolveDiscrepancy,
                    notes: notes.trim() || undefined,
                },
            })
            message.success(res.message)
            setTarget(null)
            setNotes('')
            setResolveDiscrepancy(false)
        } catch (err) {
            message.error(parseApiError(err).message)
        }
    }

    return (
        <SectionCard
            title={`Kết quả xét nghiệm chờ Trưởng khoa phê duyệt (${query.data?.totalCount ?? 0})`}
            subtitle="Áp dụng nguyên tắc phân tách nhiệm vụ: người phê duyệt không được trùng với Kỹ thuật viên nhập kết quả."
            extra={
                <div style={{ display: 'flex', gap: 8 }}>
                    <Input.Search
                        allowClear
                        placeholder="Tìm mã túi hoặc người hiến..."
                        style={{ width: 240 }}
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
            <Table<LabTestResult>
                size="small"
                rowKey="testId"
                loading={query.isLoading}
                dataSource={rows}
                pagination={{ pageSize: 10, hideOnSinglePage: true }}
                locale={{
                    emptyText: (
                        <Empty
                            image={Empty.PRESENTED_IMAGE_SIMPLE}
                            description="Hiện không có kết quả xét nghiệm nào chờ phê duyệt."
                        />
                    ),
                }}
                columns={[
                    {
                        title: 'Mã túi / Người hiến',
                        key: 'bag',
                        render: (_, r) => (
                            <div>
                                <div className="inv-mono" style={{ fontWeight: 700 }}>{r.barcode}</div>
                                <div style={{ fontSize: 12, color: 'var(--c-text-muted)' }}>
                                    {r.donorName || 'Nguồn ngoài'}
                                    {r.componentTypeName ? ` - ${r.componentTypeName}` : ''}
                                    {r.volumeMl ? ` (${r.volumeMl} ml)` : ''}
                                </div>
                            </div>
                        ),
                    },
                    {
                        title: 'Nhóm máu định được',
                        key: 'blood',
                        width: 170,
                        render: (_, r) => (
                            <div style={{ display: 'grid', gap: 4 }}>
                                <div style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                                    <BloodGroupTag value={r.confirmedBloodGroup} size="sm" />
                                    {r.aboForward && r.aboReverse && (
                                        <span style={{ fontSize: 11, color: 'var(--c-text-muted)' }}>
                                            (2 PP: {r.aboForward}/{r.aboReverse})
                                        </span>
                                    )}
                                </div>
                                {r.hasBloodGroupDiscrepancy && (
                                    <StatusPill tone="danger">
                                        Bất đồng (Hồ sơ: {r.donorConfirmedBloodGroup})
                                    </StatusPill>
                                )}
                            </div>
                        ),
                    },
                    {
                        title: '5 TTI + 3 NAT + KTBT',
                        key: 'summary',
                        render: (_, r) => (
                            <div style={{ fontSize: 12, display: 'grid', gap: 2 }}>
                                <div>
                                    5 TTI: HIV <b>{formatTestResultLabel(r.hivResult)}</b>, HBV <b>{formatTestResultLabel(r.hbvResult)}</b>, HCV <b>{formatTestResultLabel(r.hcvResult)}</b>, Giang mai <b>{formatTestResultLabel(r.syphilisResult)}</b>, Sốt rét <b>{formatTestResultLabel(r.malariaResult)}</b>
                                </div>
                                <div style={{ color: 'var(--c-text-muted)' }}>
                                    NAT: HIV {formatTestResultLabel(r.natHiv)} / HBV {formatTestResultLabel(r.natHbv)} / HCV {formatTestResultLabel(r.natHcv)} - KTBT: {formatTestResultLabel(r.irregularAntibody)}
                                </div>
                            </div>
                        ),
                    },
                    {
                        title: 'Kết luận',
                        dataIndex: 'overallConclusion',
                        width: 175,
                        render: (c: LabTestResult['overallConclusion']) => (
                            <StatusPill tone={c === 'PASSED' ? 'success' : c === 'INCONCLUSIVE' ? 'warning' : 'danger'}>
                                {formatConclusionLabel(c)}
                            </StatusPill>
                        ),
                    },
                    {
                        title: 'KTV nhập / Lúc nhập',
                        key: 'tech',
                        width: 170,
                        render: (_, r) => (
                            <div style={{ fontSize: 12 }}>
                                <div>{r.technicianName}</div>
                                <div style={{ color: 'var(--c-text-muted)' }}>{fmtDateTime(r.testedAt)}</div>
                            </div>
                        ),
                    },
                    {
                        title: 'Thao tác',
                        key: 'act',
                        width: 150,
                        align: 'right',
                        render: (_, r) => {
                            const isSelf = Boolean(user?.userId && user.userId === r.technicianId)
                            if (!canApprove) {
                                return <span style={{ fontSize: 12, color: 'var(--c-text-muted)' }}>Chỉ Trưởng khoa duyệt</span>
                            }
                            return (
                                <Tooltip title={isSelf ? 'Không thể tự phê duyệt kết quả do chính bạn nhập' : undefined}>
                                    <Button
                                        type="primary"
                                        size="small"
                                        icon={<CheckCircleOutlined />}
                                        disabled={isSelf}
                                        onClick={() => openApprove(r)}
                                    >
                                        Phê duyệt
                                    </Button>
                                </Tooltip>
                            )
                        },
                    },
                ]}
            />

            <Modal
                open={target !== null}
                title={target ? `Phê duyệt kết quả xét nghiệm túi ${target.barcode}` : ''}
                okText="Xác nhận phê duyệt"
                cancelText="Đóng"
                style={{ top: 24, paddingBottom: 24 }}
                okButtonProps={{ loading: approveM.isPending }}
                onCancel={() => setTarget(null)}
                onOk={() => void handleConfirmApprove()}
                destroyOnHidden
            >
                {target && (
                    <div style={{ display: 'grid', gap: 12 }}>
                        <Alert
                            type={
                                target.overallConclusion === 'FAILED' || target.hasBloodGroupDiscrepancy
                                    ? 'error'
                                    : target.overallConclusion === 'INCONCLUSIVE'
                                      ? 'warning'
                                      : 'info'
                            }
                            showIcon
                            icon={target.hasBloodGroupDiscrepancy ? <WarningOutlined /> : undefined}
                            title={`Kết luận: ${formatConclusionLabel(target.overallConclusion)} - Nhóm máu: ${target.confirmedBloodGroup}`}
                            description={
                                target.hasBloodGroupDiscrepancy
                                    ? `Túi đang bị khóa do bất đồng nhóm máu (Kết quả mới ${target.confirmedBloodGroup} khác hồ sơ khẳng định trước đó ${target.donorConfirmedBloodGroup}).`
                                    : target.overallConclusion === 'PASSED'
                                      ? 'Sau khi phê duyệt, túi máu sẽ chuyển sang trạng thái Đạt xét nghiệm và cập nhật nhóm máu khẳng định cho hồ sơ người hiến.'
                                      : 'Túi máu tiếp tục được giữ ở trạng thái khóa cách ly theo quy định an toàn truyền máu.'
                            }
                        />

                        {target.hasBloodGroupDiscrepancy && target.overallConclusion === 'PASSED' && (
                            <Checkbox
                                checked={resolveDiscrepancy}
                                onChange={(e) => setResolveDiscrepancy(e.target.checked)}
                            >
                                Xác nhận đã kiểm tra lại đoạn dây túi / mẫu lưu và thống nhất mở khóa sang Đạt xét nghiệm với nhóm máu {target.confirmedBloodGroup}
                            </Checkbox>
                        )}

                        <div>
                            <label style={{ display: 'block', fontSize: 13, fontWeight: 600, marginBottom: 4 }}>
                                Ghi chú phê duyệt {target.hasBloodGroupDiscrepancy ? '(Bắt buộc giải trình)' : '(tùy chọn)'}
                            </label>
                            <Input.TextArea
                                rows={3}
                                maxLength={500}
                                value={notes}
                                onChange={(e) => setNotes(e.target.value)}
                                placeholder="Nhập ý kiến thẩm định của Trưởng khoa / KTV trưởng..."
                            />
                        </div>
                    </div>
                )}
            </Modal>
        </SectionCard>
    )
}
