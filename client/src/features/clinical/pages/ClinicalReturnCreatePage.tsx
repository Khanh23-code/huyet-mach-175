import { PageContainer, PageHeader } from '@/shared/components'
import { ClinicalReturnCreatePanel } from '../components/ClinicalReturnCreatePanel'
import './ClinicalBloodRequestsPage.css'

export default function ClinicalReturnCreatePage() {
    return (
        <PageContainer>
            <PageHeader
                breadcrumb={[
                    { title: 'Yêu cầu máu Lâm sàng', path: '/clinical/requests' },
                    { title: 'Hoàn trả lô túi máu' },
                ]}
                title="Đóng gói & Xuất Lô Hoàn trả Túi máu"
                subtitle="Quét liên tiếp từng túi máu cần hoàn trả vào thùng, chọn lý do trả cho từng túi và chốt sinh 1 mã barcode lô duy nhất gửi về Ngân hàng máu."
            />

            <ClinicalReturnCreatePanel />
        </PageContainer>
    )
}
