import { useState } from 'react'
import { Button, Popconfirm, Select, Space, Table, message } from 'antd'
import { parseApiError } from '@/services/apiError'
import { fmtDateTime } from '@/shared/formatters/date'
import { formatMl } from '@/shared/utils/volumePolicy'
import { SectionCard, StatusPill } from '@/shared/components'
import { useCancelDisposal, useDisposals, useExecuteDisposal } from '../disposalsHooks'
import { DISPOSAL_STATUS_TONE, STATUS_OPTIONS } from '../disposalsFormat'
import DisposalDetailDrawer from './DisposalDetailDrawer'
import ExecuteDisposalModal from './ExecuteDisposalModal'
import type { DisposalRecord, ExecuteDisposalRequest } from '../disposalsTypes'

interface Props {
    canEdit: boolean
}

const DEFAULT_PAGE_SIZE = 20

export default function DisposalRecordsPanel({ canEdit }: Props) {
    const [status, setStatus] = useState<string | undefined>()
    const [page, setPage] = useState(1)
    const [pageSize, setPageSize] = useState(DEFAULT_PAGE_SIZE)
    const [openId, setOpenId] = useState<string | null>(null)
    const [executingRecord, setExecutingRecord] = useState<Pick<
        DisposalRecord,
        'disposalId' | 'disposalCode' | 'totalBags' | 'totalVolumeMl' | 'reasonText'
    > | null>(null)

    const { data, isLoading, isFetching } = useDisposals({ status, pageNumber: page, pageSize })
    const cancel = useCancelDisposal()
    const execute = useExecuteDisposal()

    const doCancel = async (id: string) => {
        try {
            await cancel.mutateAsync({ id })
            message.success('Đã rút biên bản, các túi được khôi phục trạng thái trước đó')
            setOpenId(null)
        } catch (e) {
            message.error(parseApiError(e).message)
        }
    }

    const doExecute = async (id: string, body: ExecuteDisposalRequest) => {
        try {
            await execute.mutateAsync({ id, body })
            message.success('Đã ghi nhận biên bản tiêu hủy vật lý, các túi chuyển sang trạng thái Đã tiêu hủy')
            setExecutingRecord(null)
            setOpenId(null)
        } catch (e) {
            message.error(parseApiError(e).message)
        }
    }

    const actionsFor = (
        r: Pick<DisposalRecord, 'disposalId' | 'disposalCode' | 'totalBags' | 'totalVolumeMl' | 'reasonText' | 'status'>,
    ) => (
        <>
            {canEdit && r.status === 'PENDING_APPROVAL' && (
                <Popconfirm
                    title="Rút biên bản này?"
                    description="Các túi trong lô được khôi phục trạng thái trước khi khóa."
                    okText="Rút biên bản"
                    cancelText="Không"
                    onConfirm={() => doCancel(r.disposalId)}
                >
                    <Button danger loading={cancel.isPending}>Rút biên bản</Button>
                </Popconfirm>
            )}
            {canEdit && r.status === 'APPROVED' && (
                <Button type="primary" onClick={() => setExecutingRecord(r)}>
                    Xác nhận đã tiêu hủy
                </Button>
            )}
        </>
    )

    return (
        <SectionCard>
            <div className="disp-tools">
                <Select
                    style={{ minWidth: 240 }}
                    placeholder="Mọi trạng thái"
                    allowClear
                    options={STATUS_OPTIONS}
                    value={status}
                    onChange={(v) => {
                        setStatus(v)
                        setPage(1)
                    }}
                />
            </div>
            <Table<DisposalRecord>
                size="middle"
                rowKey="disposalId"
                loading={isLoading || isFetching}
                dataSource={data?.items ?? []}
                scroll={{ x: 880 }}
                locale={{ emptyText: 'Chưa có biên bản nào' }}
                pagination={{
                    current: page,
                    pageSize,
                    total: data?.totalCount ?? 0,
                    showSizeChanger: true,
                    pageSizeOptions: ['10', '20', '50', '100'],
                    showTotal: (t, [a, b]) => `Hiển thị ${a}–${b} / ${t} biên bản`,
                    onChange: (p, ps) => {
                        setPage(ps !== pageSize ? 1 : p)
                        setPageSize(ps)
                    },
                }}
                columns={[
                    { title: 'Mã biên bản', dataIndex: 'disposalCode', render: (v: string) => <span className="inv-mono">{v}</span> },
                    {
                        title: 'Số túi / Thể tích',
                        key: 'totalBagsVolume',
                        width: 150,
                        render: (_: unknown, r) => (
                            <span>
                                <strong>{r.totalBags} túi</strong>
                                {r.totalVolumeMl != null && r.totalVolumeMl > 0
                                    ? ` (${formatMl(r.totalVolumeMl)})`
                                    : ''}
                            </span>
                        ),
                    },
                    { title: 'Túi máu', dataIndex: 'barcodesSummary', ellipsis: true },
                    { title: 'Lý do', dataIndex: 'reasonText' },
                    {
                        title: 'Trạng thái',
                        dataIndex: 'status',
                        render: (_: unknown, r) => (
                            <StatusPill tone={DISPOSAL_STATUS_TONE[r.status]}>{r.statusText}</StatusPill>
                        ),
                    },
                    { title: 'Lập lúc', dataIndex: 'requestedAt', width: 150, render: (v: string) => fmtDateTime(v) },
                    {
                        title: '',
                        key: 'act',
                        width: 80,
                        render: (_: unknown, r) => <Button type="link" onClick={() => setOpenId(r.disposalId)}>Chi tiết</Button>,
                    },
                ]}
            />
            <DisposalDetailDrawer
                id={openId}
                onClose={() => setOpenId(null)}
                actions={(d) => <Space>{actionsFor(d)}</Space>}
            />
            <ExecuteDisposalModal
                record={executingRecord}
                submitting={execute.isPending}
                onClose={() => setExecutingRecord(null)}
                onSubmit={doExecute}
            />
        </SectionCard>
    )
}