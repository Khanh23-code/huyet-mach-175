import { Alert, Button, Table } from 'antd'
import { CloseCircleOutlined, RightOutlined } from '@ant-design/icons'
import { PERMISSIONS } from '@/config/permissions'
import Can from '@/features/auth/components/Can'
import { getIssuanceModeMeta } from '@/features/clinical/format'
import { StatusPill } from '@/shared/components'
import { fmtDate } from '@/shared/formatters/date'
import { formatMl } from '@/shared/utils/volumePolicy'
import type { BloodRequestDetailDto } from '../../types'

interface RequestReviewTabProps {
    requestDetail: BloodRequestDetailDto
    canApprove: boolean
    isPendingRequest: boolean
    onReject: () => void
    onProceedToAllocation: () => void
}

export default function RequestReviewTab({
    requestDetail,
    canApprove,
    isPendingRequest,
    onReject,
    onProceedToAllocation,
}: RequestReviewTabProps) {
    return (
        <div className="review-panel">
            <div className="review-grid">
                <div className="review-item">
                    <span className="review-label">Bệnh nhân</span>
                    <span className="review-value">
                        {requestDetail.patientName} ({requestDetail.patientCode})
                        {requestDetail.patientGender ? ` - ${requestDetail.patientGender}` : ''}
                        {requestDetail.patientDateOfBirth ? ` - ${fmtDate(requestDetail.patientDateOfBirth)}` : ''}
                    </span>
                </div>
                <div className="review-item">
                    <span className="review-label">Chế độ cấp phát</span>
                    <span className="review-value">
                        <StatusPill tone={getIssuanceModeMeta(requestDetail.issuanceMode).tone} dot={false}>
                            {requestDetail.issuanceModeText || getIssuanceModeMeta(requestDetail.issuanceMode).label}
                        </StatusPill>
                    </span>
                </div>
                <div className="review-item">
                    <span className="review-label">Khoa yêu cầu</span>
                    <span className="review-value">{requestDetail.departmentName || 'Chưa cập nhật'}</span>
                </div>
                <div className="review-item">
                    <span className="review-label">Bác sĩ chỉ định</span>
                    <span className="review-value">{requestDetail.doctorName || 'Chưa cập nhật'}</span>
                </div>
                <div className="review-item">
                    <span className="review-label">Thời gian tạo phiếu</span>
                    <span className="review-value">
                        {new Date(requestDetail.createdAt).toLocaleString('vi-VN')}
                    </span>
                </div>
                <div className="review-item">
                    <span className="review-label">Tiền sử truyền máu / mang thai 3 tháng</span>
                    <span className="review-value">
                        {requestDetail.hasRecentTransfusionOrPregnancy
                            ? 'Có (áp dụng hạn mẫu 72 giờ)'
                            : 'Không ghi nhận'}
                    </span>
                </div>
                {requestDetail.physicianEmergencyApproval && (
                    <div className="review-item" style={{ gridColumn: 'span 2' }}>
                        <span className="review-label">Bác sĩ xác nhận cấp tối khẩn</span>
                        <span className="review-value">{requestDetail.physicianEmergencyApproval}</span>
                    </div>
                )}
                <div className="review-item" style={{ gridColumn: 'span 2' }}>
                    <span className="review-label">Chẩn đoán lâm sàng</span>
                    <span className="review-value">{requestDetail.diagnosis || 'Không có ghi chú'}</span>
                </div>
            </div>

            <div>
                <div className="section-subheading">Danh sách chế phẩm yêu cầu</div>
                <Table
                    dataSource={requestDetail.items}
                    rowKey="requestItemId"
                    pagination={false}
                    size="small"
                    columns={[
                        {
                            title: 'Tên chế phẩm',
                            dataIndex: 'componentName',
                            key: 'componentName',
                            render: (val, row) => (
                                <div>
                                    <strong>{val}</strong>
                                    <div style={{ fontSize: 11, color: 'var(--c-text-muted)' }}>
                                        Mã: {row.componentCode}
                                    </div>
                                </div>
                            ),
                        },
                        {
                            title: 'Yêu cầu',
                            dataIndex: 'requestedVolumeMl',
                            key: 'requestedVolumeMl',
                            align: 'center',
                            render: (val) => formatMl(val),
                        },
                        {
                            title: 'Đã giữ chỗ',
                            dataIndex: 'allocatedVolumeMl',
                            key: 'allocatedVolumeMl',
                            align: 'center',
                            render: (val, row) => (
                                <StatusPill tone={val > 0 ? 'success' : 'neutral'} dot={false}>
                                    {formatMl(val)} ({row.allocatedUnits} túi)
                                </StatusPill>
                            ),
                        },
                        {
                            title: 'Còn thiếu',
                            key: 'shortage',
                            align: 'center',
                            render: (_, row) => {
                                if (row.isFulfilled) {
                                    return (
                                        <StatusPill tone="success" dot={false}>
                                            {row.isFulfilledWithinTolerance ? 'Đủ (quy cách túi)' : 'Đã đủ'}
                                        </StatusPill>
                                    )
                                }
                                return (
                                    <StatusPill tone="danger" dot={false}>
                                        {formatMl(row.remainingVolumeMl)}
                                    </StatusPill>
                                )
                            },
                        },
                    ]}
                />
            </div>

            {requestDetail.allocations && requestDetail.allocations.length > 0 && (
                <div>
                    <div className="section-subheading">Túi máu đã được giữ chỗ / cấp phát</div>
                    <Table
                        dataSource={requestDetail.allocations}
                        rowKey="allocationId"
                        pagination={false}
                        size="small"
                        columns={[
                            {
                                title: 'Mã túi (Barcode)',
                                dataIndex: 'barcode',
                                key: 'barcode',
                                render: (val) => (
                                    <code style={{ fontFamily: 'var(--font-mono)', fontWeight: 700 }}>
                                        {val}
                                    </code>
                                ),
                            },
                            {
                                title: 'Chế phẩm',
                                dataIndex: 'componentName',
                                key: 'componentName',
                            },
                            {
                                title: 'Thể tích',
                                dataIndex: 'volumeMl',
                                key: 'volumeMl',
                                render: (val) => `${val} ml`,
                            },
                            {
                                title: 'Trạng thái phân bổ',
                                dataIndex: 'status',
                                key: 'status',
                                render: (val) => (
                                    <StatusPill
                                        tone={
                                            val === 'RESERVED'
                                                ? 'info'
                                                : val === 'ISSUED'
                                                  ? 'purple'
                                                  : 'success'
                                        }
                                    >
                                        {val}
                                    </StatusPill>
                                ),
                            },
                            {
                                title: 'Người giữ chỗ',
                                dataIndex: 'reservedByName',
                                key: 'reservedByName',
                            },
                        ]}
                    />
                </div>
            )}

            {!canApprove ? (
                <Alert
                    type="warning"
                    showIcon
                    message="Chế độ chỉ xem"
                    description="Tài khoản hiện tại không có quyền điều phối hoặc giữ chỗ túi máu."
                />
            ) : !isPendingRequest ? (
                <Alert
                    type="info"
                    showIcon
                    message="Phiếu không còn ở trạng thái chờ xử lý"
                    description="Chỉ các phiếu đang chờ điều phối mới có thể thẩm định từ chối hoặc tiếp tục chọn giữ chỗ túi máu."
                />
            ) : (
                <Alert
                    type="info"
                    showIcon
                    message="Lưu ý quy trình thẩm định"
                    description="Nút 'Tiến hành điều phối' xác nhận hoàn tất rà soát thông tin để mở bước Chọn & giữ chỗ túi máu; trạng thái phiếu trên hệ thống vẫn giữ là PENDING cho đến khi xác nhận giữ chỗ đạt thể tích yêu cầu."
                />
            )}

            <Can do={PERMISSIONS.BLOOD_REQUEST_APPROVE}>
                <div className="review-actions-bar">
                    <Button
                        danger
                        icon={<CloseCircleOutlined />}
                        onClick={onReject}
                        disabled={!isPendingRequest}
                    >
                        Từ chối yêu cầu
                    </Button>

                    <Button
                        type="primary"
                        icon={<RightOutlined />}
                        disabled={!isPendingRequest}
                        onClick={onProceedToAllocation}
                    >
                        Tiến hành điều phối
                    </Button>
                </div>
            </Can>
        </div>
    )
}
