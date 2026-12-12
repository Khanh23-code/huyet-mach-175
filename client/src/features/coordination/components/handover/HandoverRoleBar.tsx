import { InboxOutlined } from '@ant-design/icons'

interface HandoverRoleBarProps {
    displayName: string
    roleLabel?: string | null
}

export default function HandoverRoleBar({ displayName, roleLabel }: HandoverRoleBarProps) {
    return (
        <div className="handover-role-bar">
            <div className="handover-role-info">
                <div className="handover-role-icon">
                    <InboxOutlined />
                </div>
                <div>
                    <div className="handover-role-title">Kỹ thuật viên Khoa Truyền máu</div>
                    <div className="handover-role-sub">
                        {displayName} - {roleLabel || 'Kho Trung tâm'}
                    </div>
                </div>
            </div>
            <span className="handover-role-badge">BBNK</span>
        </div>
    )
}
