import { Tabs } from 'antd'
import { PageContainer, PageHeader, SectionCard } from '@/shared/components'
import BagStatusAuditTab from '../components/BagStatusAuditTab'
import SystemAuditTab from '../components/SystemAuditTab'

export default function AuditLogsPage() {
    return (
        <PageContainer>
            <PageHeader
                breadcrumb={[{ title: 'Quản trị hệ thống' }, { title: 'Nhật ký kiểm toán' }]}
                title="Nhật ký kiểm toán hệ thống"
                subtitle="Tra cứu, lọc đa tiêu chí và xuất báo cáo CSV nhật ký thao tác hệ thống và vòng đời túi máu (append-only)."
            />

            <SectionCard>
                <Tabs
                    defaultActiveKey="system"
                    items={[
                        {
                            key: 'system',
                            label: 'Nhật ký hệ thống (Audit Logs)',
                            children: <SystemAuditTab />,
                        },
                        {
                            key: 'blood-bags',
                            label: 'Vòng đời túi máu (Status Logs)',
                            children: <BagStatusAuditTab />,
                        },
                    ]}
                />
            </SectionCard>
        </PageContainer>
    )
}
