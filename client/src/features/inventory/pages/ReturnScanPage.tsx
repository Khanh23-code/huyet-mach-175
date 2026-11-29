import { useCallback, useState } from 'react'
import { App, Button, Empty } from 'antd'
import { ReloadOutlined, ScanOutlined } from '@ant-design/icons'
import { useNavigate } from 'react-router-dom'
import { usePermission } from '@/features/auth/usePermission'
import { PERMISSIONS } from '@/config/permissions'
import { parseApiError } from '@/services/apiError'
import { formatDateTime } from '@/shared/formatters/date'
import {
    BarcodeScanBox,
    BloodGroupTag,
    PageContainer,
    PageHeader,
    SectionCard,
    StatusPill,
} from '@/shared/components'
import { returnsApi } from '../returnsApi'
import { usePendingReturns } from '../returnsHooks'
import '@/shared/styles/HandoverLayout.css'
import './ReturnPages.css'

export default function ReturnScanPage() {
    const { message } = App.useApp()
    const navigate = useNavigate()
    const { can } = usePermission()
    const canApprove = can(PERMISSIONS.BLOOD_RETURN_APPROVE)

    const {
        data: pendingPage,
        isLoading: isPendingLoading,
        isFetching: isPendingFetching,
        refetch: refetchPending,
    } = usePendingReturns({ pageNumber: 1, pageSize: 20 })

    const [scanning, setScanning] = useState(false)
    const [errorMsg, setErrorMsg] = useState<string | null>(null)

    const handleScan = useCallback(
        async (rawBarcode: string) => {
            const barcode = rawBarcode.trim()
            if (!barcode) return

            if (!canApprove) {
                const msg = 'Tài khoản của bạn chưa có quyền kiểm định túi máu hoàn trả.'
                setErrorMsg(msg)
                message.error(msg)
                return
            }

            setScanning(true)
            setErrorMsg(null)

            try {
                const inspection = await returnsApi.scan(barcode)

                if (inspection.finalAction !== 'PENDING_INSPECTION') {
                    const msg = `Phiếu hoàn trả ${inspection.returnCode} của túi ${inspection.barcode} đã được xử lý trước đó.`
                    setErrorMsg(msg)
                    message.warning(msg)
                    return
                }

                if (inspection.bagStatus !== 'LOCKED') {
                    const msg = `Túi máu ${inspection.barcode} hiện không ở trạng thái tạm khóa chờ kiểm định.`
                    setErrorMsg(msg)
                    message.error(msg)
                    return
                }

                navigate(`/inventory/returns/${encodeURIComponent(inspection.barcode)}`, {
                    state: { inspection },
                })
            } catch (err) {
                const msg = parseApiError(err).message
                setErrorMsg(msg)
                message.error(msg)
            } finally {
                setScanning(false)
            }
        },
        [canApprove, message, navigate],
    )

    const pendingItems = pendingPage?.items || []

    return (
        <PageContainer>
            <PageHeader
                breadcrumb={[{ title: 'Túi máu & Kho' }, { title: 'Tiếp nhận hoàn trả' }]}
                title="Tiếp nhận hoàn trả túi máu"
                subtitle="Quét barcode túi máu được hoàn trả từ khoa lâm sàng để tra cứu phiếu và chuyển sang bước thẩm định bảo quản."
                extra={
                    <StatusPill tone={pendingPage?.totalCount ? 'warning' : 'primary'} pulse={Boolean(pendingPage?.totalCount)}>
                        {pendingPage?.totalCount ? `${pendingPage.totalCount} túi chờ kiểm định` : 'Sẵn sàng tiếp nhận trả'}
                    </StatusPill>
                }
            />

            <div className="return-scan-grid">
                <SectionCard
                    title="Quét mã túi máu hoàn trả"
                    subtitle="Quét barcode hoặc nhập mã thủ công để tra cứu túi máu và phiếu hoàn trả đang chờ kiểm định."
                >
                    <BarcodeScanBox
                        title="Chờ quét mã barcode"
                        description="Đưa mã vạch túi máu hoàn trả vào máy đọc hoặc nhập mã thủ công bên dưới."
                        placeholder="Nhập mã túi máu thủ công..."
                        submitLabel="Tra cứu"
                        loading={scanning}
                        errorMessage={errorMsg}
                        onClearError={() => setErrorMsg(null)}
                        onScan={handleScan}
                    />
                </SectionCard>

                <SectionCard
                    title="Phiếu hoàn trả chờ kiểm định"
                    subtitle="Danh sách túi máu đang được tạm khóa chờ kiểm định từ khoa lâm sàng."
                    extra={
                        <Button
                            size="small"
                            icon={<ReloadOutlined spin={isPendingFetching} />}
                            onClick={() => void refetchPending()}
                            disabled={isPendingLoading || isPendingFetching}
                        >
                            Làm mới
                        </Button>
                    }
                >
                    {pendingItems.length > 0 ? (
                        <div className="return-pending-list">
                            {pendingItems.map((item) => {
                                const hasClinicalWarning = (item.clinicalChecklistWarnings?.length ?? 0) > 0
                                const mustDiscard = item.isExpired || item.requiresMandatoryDiscard

                                return (
                                    <div
                                        key={item.returnId}
                                        className={`return-pending-item${mustDiscard ? ' is-discard' : ''}`}
                                    >
                                        <div className="return-pending-item__top">
                                            <span className="return-pending-item__code">{item.barcode}</span>
                                            {item.isExpired ? (
                                                <StatusPill tone="danger">Đã hết hạn</StatusPill>
                                            ) : item.requiresMandatoryDiscard ? (
                                                <StatusPill tone="danger">Bắt buộc tiêu hủy</StatusPill>
                                            ) : hasClinicalWarning ? (
                                                <StatusPill tone="warning">Có lưu ý bảo quản</StatusPill>
                                            ) : (
                                                <StatusPill tone="primary">Chờ kiểm định</StatusPill>
                                            )}
                                        </div>

                                        <div className="return-pending-item__title">
                                            <BloodGroupTag value={item.bloodType} size="sm" />
                                            <span>
                                                {item.componentName} ({item.volumeMl} ml)
                                            </span>
                                        </div>

                                        <div className="return-pending-item__meta">
                                            {item.departmentName || 'Khoa lâm sàng'} - Mã phiếu: {item.returnCode}
                                        </div>

                                        <div className="return-pending-item__sub" title={item.returnReason}>
                                            Lý do: {item.returnReason}
                                        </div>

                                        <div className="return-pending-item__footer">
                                            <div className="return-pending-item__time">
                                                Lập lúc {formatDateTime(item.processedAt)}
                                            </div>
                                            {canApprove && (
                                                <Button
                                                    size="small"
                                                    type={item.requiresMandatoryDiscard ? 'default' : 'primary'}
                                                    danger={item.requiresMandatoryDiscard}
                                                    ghost={!item.requiresMandatoryDiscard}
                                                    icon={<ScanOutlined />}
                                                    loading={scanning}
                                                    onClick={() => void handleScan(item.barcode)}
                                                >
                                                    {item.requiresMandatoryDiscard ? 'Mở & chuyển hủy' : 'Kiểm định'}
                                                </Button>
                                            )}
                                        </div>
                                    </div>
                                )
                            })}
                        </div>
                    ) : (
                        !isPendingLoading && (
                            <Empty
                                image={Empty.PRESENTED_IMAGE_SIMPLE}
                                description="Hiện chưa có phiếu hoàn trả nào đang chờ kiểm định."
                            />
                        )
                    )}
                </SectionCard>
            </div>
        </PageContainer>
    )
}
