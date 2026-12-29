import { useEffect, useMemo, useState } from 'react'
import { Empty, Input, Skeleton, Tabs, message } from 'antd'
import { BarcodeOutlined } from '@ant-design/icons'
import { usePermission } from '@/features/auth/usePermission'
import { PERMISSIONS } from '@/config/permissions'
import { parseApiError } from '@/services/apiError'
import { PageContainer, PageHeader, SectionCard } from '@/shared/components'
import { useExternalPendingRetyping, useLabQueue, usePendingLabApprovals } from '../labTestsHooks'
import { labTestsApi } from '../labTestsApi'
import LabTestWorkspace from '../components/LabTestWorkspace'
import LabApprovalTab from '../components/LabApprovalTab'
import ExternalRetypingTab from '../components/ExternalRetypingTab'
import BagSourceFilter from '../components/BagSourceFilter'
import BagQueueItem from '../components/BagQueueItem'
import type { LabQueueItem } from '../labTestsTypes'
import type { SourceFilterValue } from '../bagSource'
import './InventoryPages.css'
import './LabTest.css'

const REFRESH_MS = 30_000

export default function LabTestPage() {
    const { can } = usePermission()
    const [keyword, setKeyword] = useState('')
    const [search, setSearch] = useState('')
    const [sourceType, setSourceType] = useState<SourceFilterValue>('')
    const [selected, setSelected] = useState<LabQueueItem | null>(null)
    const [looking, setLooking] = useState(false)

    useEffect(() => {
        const t = setTimeout(() => setSearch(keyword.trim()), 400)
        return () => clearTimeout(t)
    }, [keyword])

    const { data, isLoading } = useLabQueue(
        { search: search || undefined, sourceType: sourceType || undefined, pageNumber: 1, pageSize: 50 },
        { refetchInterval: REFRESH_MS },
    )
    const approvalCountQuery = usePendingLabApprovals({ pageNumber: 1, pageSize: 1 })
    const retypingCountQuery = useExternalPendingRetyping({ pageNumber: 1, pageSize: 1 })

    const items = useMemo(() => data?.items ?? [], [data])

    const lookup = async () => {
        const code = keyword.trim()
        if (!code || looking) return
        setLooking(true)
        try {
            const res = await labTestsApi.queue({ search: code, pageNumber: 1, pageSize: 10 })
            const hit = res.items.find((i) => i.barcode.toLowerCase() === code.toLowerCase())
            if (hit) {
                setSelected(hit)
                setKeyword('')
            } else {
                message.warning(
                    `Túi '${code}' không có trong hàng chờ xét nghiệm. Chỉ túi đang chờ xét nghiệm và chưa có kết quả mới hiển thị tại đây.`,
                )
            }
        } catch (e) {
            message.error(parseApiError(e).message)
        } finally {
            setLooking(false)
        }
    }

    const testingContent = (
        <div className="inv-proc">
            <SectionCard bodyClassName="inv-queue">
                <Input
                    size="large"
                    prefix={<BarcodeOutlined />}
                    placeholder="Quét / nhập barcode rồi Enter"
                    value={keyword}
                    onChange={(e) => setKeyword(e.target.value)}
                    onPressEnter={lookup}
                    disabled={looking}
                    allowClear
                    autoComplete="off"
                />
                <BagSourceFilter value={sourceType} onChange={setSourceType} />
                <div className="inv-queue__list">
                    {isLoading ? (
                        <Skeleton active paragraph={{ rows: 6 }} />
                    ) : items.length === 0 ? (
                        <Empty description="Không có túi nào chờ xét nghiệm" />
                    ) : (
                        items.map((i) => (
                            <BagQueueItem
                                key={i.bagId}
                                barcode={i.barcode}
                                bloodGroup={i.expectedBloodGroup}
                                volumeMl={i.volumeMl}
                                componentTypeCode={i.componentTypeCode}
                                collectedAt={i.collectedAt}
                                expiredAt={i.expiredAt}
                                isExpired={i.isExpired}
                                source={i.source}
                                active={selected?.bagId === i.bagId}
                                onClick={() => setSelected(i)}
                            />
                        ))
                    )}
                </div>
            </SectionCard>

            <div>
                {selected ? (
                    <LabTestWorkspace
                        key={selected.bagId}
                        item={selected}
                        canEdit={can(PERMISSIONS.LAB_EDIT)}
                        canDispose={can(PERMISSIONS.DISPOSAL_EDIT)}
                        onDone={() => setSelected(null)}
                    />
                ) : (
                    <SectionCard>
                        <Empty description="Chọn hoặc quét một túi máu để nhập kết quả xét nghiệm" />
                    </SectionCard>
                )}
            </div>
        </div>
    )

    const queueCount = data?.totalCount ?? 0
    const approvalCount = approvalCountQuery.data?.totalCount ?? 0
    const retypingCount = retypingCountQuery.data?.totalCount ?? 0

    return (
        <PageContainer>
            <PageHeader
                breadcrumb={[{ title: 'Túi máu & Kho' }, { title: 'Xét nghiệm túi máu' }]}
                title="Xét nghiệm & Định nhóm máu"
                subtitle="Sàng lọc 5 tác nhân truyền nhiễm, xét nghiệm NAT, định nhóm ABO 2 phương pháp, phê duyệt kết quả và định nhóm xác nhận nguồn ngoài."
            />

            <Tabs
                defaultActiveKey={can(PERMISSIONS.LAB_APPROVE) && !can(PERMISSIONS.LAB_EDIT) ? 'approval' : 'testing'}
                items={[
                    {
                        key: 'testing',
                        label: `Hàng chờ xét nghiệm (${queueCount})`,
                        children: testingContent,
                    },
                    {
                        key: 'approval',
                        label: `Chờ Trưởng khoa phê duyệt (${approvalCount})`,
                        children: <LabApprovalTab canApprove={can(PERMISSIONS.LAB_APPROVE)} />,
                    },
                    {
                        key: 'retyping',
                        label: `Định nhóm xác nhận nguồn ngoài (${retypingCount})`,
                        children: <ExternalRetypingTab canEdit={can(PERMISSIONS.LAB_EDIT)} />,
                    },
                ]}
            />
        </PageContainer>
    )
}
