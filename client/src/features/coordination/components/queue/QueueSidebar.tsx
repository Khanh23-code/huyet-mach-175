import { Alert, Empty, Input, Pagination, Select, Skeleton } from 'antd'
import { SearchOutlined } from '@ant-design/icons'
import { BloodGroupTag, StatusPill, UrgencyTag } from '@/shared/components'
import { getIssuanceModeMeta } from '@/features/clinical/format'
import { formatBloodGroup } from '@/shared/formatters/medical'
import { formatMl } from '@/shared/utils/volumePolicy'
import type { PagedResult } from '@/shared/types/api'
import type {
    BloodCoordinationQueueFilter,
    CoordinationQueueItemDto,
    CoordinationQueueSortBy,
} from '../../types'

const URGENCY_PILLS: Array<{ value: string | undefined; label: string }> = [
    { value: undefined, label: 'Tất cả' },
    { value: 'EMERGENCY', label: 'Cấp cứu' },
    { value: 'URGENT', label: 'Khẩn' },
    { value: 'ROUTINE', label: 'Kế hoạch' },
]

const SORT_OPTIONS: Array<{ value: CoordinationQueueSortBy; label: string }> = [
    { value: 'newest', label: 'Mới nhất' },
    { value: 'oldest', label: 'Cũ nhất' },
    { value: 'urgency', label: 'Ưu tiên khẩn cấp' },
]

interface QueueSidebarProps {
    data: PagedResult<CoordinationQueueItemDto> | null | undefined
    loading: boolean
    error: string | null
    filter: BloodCoordinationQueueFilter
    selectedRequestId: string | null
    onFilterChange: (updater: (prev: BloodCoordinationQueueFilter) => BloodCoordinationQueueFilter) => void
    onSelectRequest: (requestId: string) => void
}

export default function QueueSidebar({
    data,
    loading,
    error,
    filter,
    selectedRequestId,
    onFilterChange,
    onSelectRequest,
}: QueueSidebarProps) {
    return (
        <div className="queue-list-card">
            <div className="queue-list-header">
                <h2 className="queue-list-title">
                    Hàng đợi ({data?.totalCount ?? 0})
                </h2>
                <Select<CoordinationQueueSortBy>
                    size="small"
                    value={filter.sortBy ?? 'newest'}
                    options={SORT_OPTIONS}
                    onChange={(sortBy) => onFilterChange((prev) => ({ ...prev, sortBy, pageNumber: 1 }))}
                    style={{ width: 145 }}
                    aria-label="Sắp xếp hàng đợi yêu cầu"
                />
            </div>

            <Input
                placeholder="Tìm mã phiếu, bệnh nhân, khoa..."
                prefix={<SearchOutlined style={{ color: 'var(--c-text-subtle)' }} />}
                allowClear
                value={filter.search}
                onChange={(e) => onFilterChange((prev) => ({ ...prev, search: e.target.value, pageNumber: 1 }))}
                className="queue-search-input"
            />

            <div className="queue-filter-pills">
                {URGENCY_PILLS.map((pill) => (
                    <button
                        key={pill.label}
                        type="button"
                        className={`filter-pill-btn ${filter.urgencyLevel === pill.value ? 'is-active' : ''}`}
                        onClick={() => onFilterChange((prev) => ({ ...prev, urgencyLevel: pill.value, pageNumber: 1 }))}
                    >
                        {pill.label}
                    </button>
                ))}
            </div>

            {error && (
                <Alert
                    message="Lỗi tải hàng đợi"
                    description={error}
                    type="error"
                    showIcon
                />
            )}

            {loading && !data && <Skeleton active paragraph={{ rows: 5 }} />}

            {!loading && data && data.items.length === 0 && (
                <Empty
                    description="Không có phiếu yêu cầu nào trong hàng đợi."
                    image={Empty.PRESENTED_IMAGE_SIMPLE}
                />
            )}

            {data && data.items.length > 0 && (
                <div className="queue-items-container">
                    {data.items.map((item) => {
                        const isSelected = selectedRequestId === item.requestId
                        const isEmergency = item.urgencyLevel === 'EMERGENCY'
                        const isUrgent = item.urgencyLevel === 'URGENT'

                        return (
                            <div
                                key={item.requestId}
                                className={`queue-item-card ${isSelected ? 'is-selected' : ''} ${
                                    isEmergency ? 'is-emergency' : isUrgent ? 'is-urgent' : ''
                                }`}
                                onClick={() => onSelectRequest(item.requestId)}
                            >
                                <div className="queue-item-top">
                                    <div>
                                        <div className="queue-item-code">{item.requestCode}</div>
                                        <div className="queue-item-dept">
                                            {item.departmentName || 'Khoa lâm sàng'}
                                        </div>
                                    </div>
                                    <div style={{ display: 'flex', gap: 6, alignItems: 'center', flexWrap: 'wrap', justifyContent: 'flex-end' }}>
                                        {item.patientBloodType && item.patientRh ? (
                                            <BloodGroupTag
                                                value={formatBloodGroup(item.patientBloodType, item.patientRh)}
                                                size="sm"
                                            />
                                        ) : (
                                            <StatusPill tone="danger" dot={false}>Chưa rõ</StatusPill>
                                        )}
                                        <UrgencyTag level={item.urgencyLevel} />
                                        {item.issuanceMode && item.issuanceMode !== 'FULL_CROSSMATCH' && (
                                            <StatusPill tone={getIssuanceModeMeta(item.issuanceMode).tone} dot={false}>
                                                {getIssuanceModeMeta(item.issuanceMode).shortLabel}
                                            </StatusPill>
                                        )}
                                    </div>
                                </div>

                                <div className="queue-item-patient">
                                    {item.patientName} ({item.patientCode})
                                </div>

                                <div className="queue-item-bottom">
                                    <span>
                                        Yêu cầu: <strong>{formatMl(item.totalRequestedVolumeMl)}</strong> - Đã giữ:{' '}
                                        <strong>{formatMl(item.totalAllocatedVolumeMl)}</strong> ({item.totalAllocatedUnits} túi)
                                    </span>
                                    <span>
                                        {new Date(item.createdAt).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}
                                    </span>
                                </div>
                            </div>
                        )
                    })}
                </div>
            )}

            {data && data.totalCount > 0 && (
                <div style={{ display: 'flex', justifyContent: 'center', paddingTop: 8 }}>
                    <Pagination
                        size="small"
                        current={filter.pageNumber}
                        pageSize={filter.pageSize}
                        total={data.totalCount}
                        showSizeChanger={false}
                        onChange={(page) => onFilterChange((prev) => ({ ...prev, pageNumber: page }))}
                    />
                </div>
            )}
        </div>
    )
}
