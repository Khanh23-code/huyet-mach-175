import { Link } from 'react-router-dom'
import { Button, Space, Typography } from 'antd'
import { FileTextOutlined, MedicineBoxOutlined, RollbackOutlined } from '@ant-design/icons'
import { useAuthStore } from '@/features/auth/authStore'
import { usePermission } from '@/features/auth/usePermission'
import { PERMISSIONS } from '@/config/permissions'
import { PageContainer, PageHeader, SectionCard } from '@/shared/components'
import ReceptionDashboard from '@/features/dashboard/components/ReceptionDashboard'
import BbnkDashboard from '@/features/dashboard/components/BbnkDashboard'

export default function DashboardPage() {
    const user = useAuthStore((s) => s.user)
    const { can, canAny } = usePermission()

    // Dashboard tiếp đón & sàng lọc cho nhân sự Tiếp nhận/Hiến máu & Quản lý (DON, MGT)
    if (can(PERMISSIONS.APPOINTMENTS_VIEW)) return <ReceptionDashboard />
    if (can(PERMISSIONS.INVENTORY_VIEW)) return <BbnkDashboard />

    if (can(PERMISSIONS.BLOOD_REQUEST_VIEW)) {
        return (
            <PageContainer>
                <PageHeader
                    breadcrumb={[{ title: 'Dashboard' }, { title: 'Khoa Lâm sàng' }]}
                    title="Tổng quan Lâm sàng"
                    subtitle="Quản lý phiếu dự trù máu, tiếp nhận bàn giao và theo dõi truyền máu tại khoa."
                />
                <SectionCard
                    title={`Xin chào ${user?.fullName ?? user?.username}`}
                    subtitle="Truy cập nhanh các nghiệp vụ yêu cầu và truyền máu lâm sàng"
                >
                    <Space wrap size="middle">
                        {can(PERMISSIONS.BLOOD_REQUEST_VIEW) && (
                            <Link to="/clinical/requests">
                                <Button type="primary" size="large" icon={<FileTextOutlined />}>
                                    Lập phiếu &amp; Theo dõi
                                </Button>
                            </Link>
                        )}
                        {canAny([PERMISSIONS.BLOOD_HANDOVER_EDIT, PERMISSIONS.TRANSFUSION_EDIT]) && (
                            <Link to="/clinical/handovers">
                                <Button size="large" icon={<MedicineBoxOutlined />}>
                                    Nhận &amp; truyền túi máu
                                </Button>
                            </Link>
                        )}
                        {can(PERMISSIONS.BLOOD_RETURN_EDIT) && (
                            <Link to="/clinical/returns">
                                <Button size="large" icon={<RollbackOutlined />}>
                                    Hoàn trả túi máu
                                </Button>
                            </Link>
                        )}
                    </Space>
                </SectionCard>
            </PageContainer>
        )
    }

    return (
        <PageContainer>
            <PageHeader breadcrumb={[{ title: 'Dashboard' }]} title="Tổng quan" />
            <SectionCard>
                <Typography.Paragraph style={{ marginBottom: 0 }}>
                    Xin chào {user?.fullName ?? user?.username}. Đăng nhập thành công.
                </Typography.Paragraph>
            </SectionCard>
        </PageContainer>
    )
}