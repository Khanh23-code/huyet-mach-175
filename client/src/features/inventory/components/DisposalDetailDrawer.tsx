import type { ReactNode } from 'react'
import { Alert, Drawer, Skeleton, Table } from 'antd'
import { fmtDateTime } from '@/shared/formatters/date'
import { formatMl } from '@/shared/utils/volumePolicy'
import { BloodGroupTag, StatusPill } from '@/shared/components'
import { useDisposalDetail } from '../disposalsHooks'
import { DISPOSAL_STATUS_TONE } from '../disposalsFormat'
import type { DisposalDetail, DisposalItem } from '../disposalsTypes'

interface Props {
    id: string | null
    onClose: () => void
    actions?: (detail: DisposalDetail) => ReactNode
}

export default function DisposalDetailDrawer({ id, onClose, actions }: Props) {
    const { data, isLoading } = useDisposalDetail(id)

    return (
        <Drawer
            open={id !== null}
            onClose={onClose}
            size={720}
            destroyOnHidden
            title={data ? `Biên bản ${data.disposalCode}` : 'Chi tiết biên bản'}
            footer={data && actions ? <div className="inv-actions">{actions(data)}</div> : undefined}
        >
            {isLoading || !data ? (
                <Skeleton active paragraph={{ rows: 8 }} />
            ) : (
                <div className="inv-result">
                    <dl className="inv-parent" style={{ gridTemplateColumns: 'repeat(3, 1fr)' }}>
                        <div>
                            <dt>Trạng thái</dt>
                            <dd><StatusPill tone={DISPOSAL_STATUS_TONE[data.status]}>{data.statusText}</StatusPill></dd>
                        </div>
                        <div><dt>Lý do</dt><dd>{data.reasonText}</dd></div>
                        <div>
                            <dt>Số túi / Thể tích</dt>
                            <dd>
                                {data.totalBags} túi (
                                {formatMl(
                                    data.totalVolumeMl ??
                                        data.items.reduce((sum, i) => sum + i.volumeMl, 0),
                                )}
                                )
                            </dd>
                        </div>
                        <div><dt>Người lập</dt><dd>{data.requestedByName || '—'}</dd></div>
                        <div><dt>Lập lúc</dt><dd>{fmtDateTime(data.requestedAt)}</dd></div>
                        <div>
                            <dt>Người duyệt</dt>
                            <dd>
                                {data.approvedByName
                                    ? `${data.approvedByName} - ${data.approvedAt ? fmtDateTime(data.approvedAt) : ''}`
                                    : '—'}
                            </dd>
                        </div>
                    </dl>

                    {data.notes && <Alert type="info" showIcon title="Ghi chú đề xuất" description={<span style={{ whiteSpace: 'pre-line' }}>{data.notes}</span>} />}
                    {data.rejectionReason && (
                        <Alert type="error" showIcon title="Lý do từ chối" description={data.rejectionReason} />
                    )}

                    {(data.status === 'DISPOSED' || data.disposedAt) && (
                        <div>
                            <div style={{ fontWeight: 600, marginBottom: 8 }}>Thông tin thực thi tiêu hủy vật lý</div>
                            <dl className="inv-parent" style={{ gridTemplateColumns: 'repeat(2, 1fr)' }}>
                                <div>
                                    <dt>Người thực thi</dt>
                                    <dd>{data.disposedByName || '—'}</dd>
                                </div>
                                <div>
                                    <dt>Thời điểm tiêu hủy</dt>
                                    <dd>{data.disposedAt ? fmtDateTime(data.disposedAt) : '—'}</dd>
                                </div>
                                <div>
                                    <dt>Phương pháp tiêu hủy</dt>
                                    <dd>{data.disposalMethodText || '—'}</dd>
                                </div>
                                <div>
                                    <dt>Người chứng kiến</dt>
                                    <dd>{data.witnessName || '—'}</dd>
                                </div>
                                <div>
                                    <dt>Số biên bản chất thải y tế</dt>
                                    <dd>{data.wasteHandoverDocNo ? <span className="inv-mono">{data.wasteHandoverDocNo}</span> : '—'}</dd>
                                </div>
                                <div>
                                    <dt>Ghi chú thực thi</dt>
                                    <dd style={{ whiteSpace: 'pre-line' }}>{data.executionNotes || '—'}</dd>
                                </div>
                            </dl>
                        </div>
                    )}

                    <Table<DisposalItem>
                        size="small"
                        rowKey="itemId"
                        pagination={false}
                        dataSource={data.items}
                        scroll={{ x: 560 }}
                        columns={[
                            { title: 'Barcode', dataIndex: 'barcode', render: (v: string) => <span className="inv-mono">{v}</span> },
                            { title: 'Nhóm máu', dataIndex: 'bloodGroup', width: 90, render: (v: string) => <BloodGroupTag value={v} size="sm" /> },
                            {
                                title: 'Chế phẩm',
                                dataIndex: 'componentTypeName',
                                render: (_: unknown, item) => item.componentTypeName || item.componentTypeCode,
                            },
                            { title: 'Thể tích', dataIndex: 'volumeMl', width: 90, render: (v: number) => `${v} ml` },
                            { title: 'Trước khi khóa', dataIndex: 'previousStatusText' },
                            { title: 'Hiện tại', dataIndex: 'currentBagStatusText' },
                        ]}
                    />
                </div>
            )}
        </Drawer>
    )
}