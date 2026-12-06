import { useState } from 'react'
import { App, Button, Empty, Input, Popconfirm, Select, Table, Tooltip } from 'antd'
import type { TableColumnsType } from 'antd'
import { EditOutlined, LockOutlined, SearchOutlined, UnlockOutlined } from '@ant-design/icons'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useAuthStore } from '@/features/auth/authStore'
import { SYSTEM_ROLE_CODES } from '@/config/rbac'
import { PERMISSIONS } from '@/config/permissions'
import { usePermission } from '@/features/auth/usePermission'
import type { RoleCode, UserItem } from '@/types/user'
import { useRoles, useUsers } from '../hooks'
import { useDebounce } from '@/shared/hooks/useDebounce'
import { initials } from '@/shared/utils/string'
import { usersApi } from '../usersApi'
import { parseApiError } from '@/services/apiError'
import { SectionCard, StatusPill } from '@/shared/components'
import EditUserModal from './EditUserModal'

const PAGE_SIZE = 10

interface UserTableProps {
    selectedRoleCodes?: RoleCode[]
    onRoleCodesChange?: (roles: RoleCode[]) => void
}

export default function UserTable({ selectedRoleCodes, onRoleCodesChange }: UserTableProps = {}) {
    const { message } = App.useApp()
    const qc = useQueryClient()
    const me = useAuthStore((s) => s.user) as
        | { id?: string | number; username?: string; roles?: string[] }
        | null

    const [keyword, setKeyword] = useState('')
    const [localRoleCodes, setLocalRoleCodes] = useState<RoleCode[]>([])
    const roleCodes = selectedRoleCodes !== undefined ? selectedRoleCodes : localRoleCodes
    const setRoleCodes = onRoleCodesChange ?? setLocalRoleCodes
    const [page, setPage] = useState(1)
    const [editing, setEditing] = useState<UserItem | null>(null)
    const debounced = useDebounce(keyword)
    const rolesQuery = useRoles()
    const { can } = usePermission()
    const roleNameByCode = new Map<string, string>(
        rolesQuery.data?.map((r): [string, string] => [r.code, r.name]),
    )

    const [prevRoleCodes, setPrevRoleCodes] = useState(roleCodes)
    if (prevRoleCodes !== roleCodes) {
        setPrevRoleCodes(roleCodes)
        setPage(1)
    }

    const { data, isLoading, isFetching, isError } = useUsers({
        keyword: debounced || undefined,
        roleCodes: roleCodes.length > 0 ? roleCodes : undefined,
        pageNumber: page,
        pageSize: PAGE_SIZE,
    })

    const toggle = useMutation({
        mutationFn: ({ id, isActive }: { id: string; isActive: boolean }) =>
            usersApi.updateStatus(id, isActive),
        onSuccess: (_, v) => {
            message.success(v.isActive ? 'Đã mở khóa tài khoản' : 'Đã khóa tài khoản')
            qc.invalidateQueries({ queryKey: ['users'] })
        },
        onError: (err) => message.error(parseApiError(err).message),
    })

    const isSelf = (u: UserItem) =>
        !!me && ((me.id !== undefined && String(me.id) === String(u.id)) || (!!me.username && me.username === u.username))

    const canManageUsers = can(PERMISSIONS.USERS_EDIT)
    const canManageRoles = can(PERMISSIONS.ROLES_EDIT)
    // BE: tài khoản mang vai trò hệ thống chỉ người có quyền quản trị vai trò mới được sửa
    const canEdit = (u: UserItem) =>
        canManageUsers && (canManageRoles || !u.roles.some((r) => SYSTEM_ROLE_CODES.includes(r)))

    const columns: TableColumnsType<UserItem> = [
        {
            title: 'HỌ VÀ TÊN',
            dataIndex: 'fullName',
            render: (name: string) => (
                <div className="um-user">
                    <span className="um-avatar">{initials(name)}</span>
                    <strong>{name}</strong>
                </div>
            ),
        },
        { title: 'MÃ NHÂN VIÊN', dataIndex: 'staffCode', render: (v: string) => <strong className="text-mono">{v}</strong> },
        { title: 'KHOA / PHÒNG', dataIndex: 'departmentName' },
        {
            title: 'VAI TRÒ ĐƯỢC GÁN',
            dataIndex: 'roles',
            render: (roles: RoleCode[]) => (
                <div className="um-roles">
                    {roles.map((r) => (
                        <span className="um-role" key={r}>
                            <b className={`um-role__code um-role__code--${r}`}>{r}</b>
                            <small>{roleNameByCode.get(r) ?? r}</small>
                        </span>
                    ))}
                </div>
            ),
        },
        {
            title: 'TRẠNG THÁI',
            dataIndex: 'isActive',
            render: (a: boolean) => (
                <StatusPill tone={a ? 'success' : 'danger'}>
                    {a ? 'Active' : 'Locked'}
                </StatusPill>
            ),
        },
        {
            title: 'THAO TÁC',
            align: 'right',
            render: (_, u) => {
                const self = isSelf(u)
                const nextActive = !u.isActive
                const editable = canEdit(u)
                const lockDisabled = self || !editable
                const lockTooltip = self
                    ? 'Không thể tự khóa tài khoản của mình'
                    : !editable
                        ? 'Bạn không đủ quyền khóa/mở khóa tài khoản này'
                        : undefined
                return (
                    <div className="um-actions">
                        <Tooltip title={editable ? 'Chỉnh sửa người dùng' : 'Bạn không đủ quyền sửa tài khoản này'}>
                            <Button
                                type="text"
                                icon={<EditOutlined />}
                                disabled={!editable}
                                onClick={() => setEditing(u)}
                            />
                        </Tooltip>
                        <Popconfirm
                            title={nextActive ? 'Mở khóa tài khoản này?' : 'Khóa tài khoản này?'}
                            okText={nextActive ? 'Mở khóa' : 'Khóa'}
                            cancelText="Hủy"
                            disabled={lockDisabled}
                            onConfirm={() => toggle.mutate({ id: u.id, isActive: nextActive })}
                        >
                            <Tooltip title={lockTooltip}>
                                <Button
                                    type="text"
                                    disabled={lockDisabled}
                                    loading={toggle.isPending && toggle.variables?.id === u.id}
                                    icon={u.isActive ? <LockOutlined /> : <UnlockOutlined style={{ color: 'var(--c-info)' }} />}
                                />
                            </Tooltip>
                        </Popconfirm>
                    </div>
                )
            },
        },
    ]

    return (
        <SectionCard
            title="Danh sách người dùng"
            subtitle="Đồng bộ từ danh mục nhân sự bệnh viện"
            noPadding
            extra={
                <div className="um-filters">
                    <Input
                        allowClear
                        className="um-search-input"
                        prefix={<SearchOutlined />}
                        placeholder="Tìm tên hoặc mã nhân viên..."
                        value={keyword}
                        onChange={(e) => { setKeyword(e.target.value); setPage(1) }}
                    />
                    <Select
                        mode="multiple"
                        allowClear
                        placeholder="Lọc theo vai trò"
                        style={{ minWidth: 200, maxWidth: 360 }}
                        maxTagCount="responsive"
                        value={roleCodes}
                        onChange={(v) => { setRoleCodes(v); setPage(1) }}
                        options={rolesQuery.data?.map((r) => ({ value: r.code, label: `${r.code} - ${r.name}` }))}
                    />
                </div>
            }
        >
            <Table<UserItem>
                rowKey="id"
                columns={canManageUsers ? columns : columns.filter((c) => c.title !== 'THAO TÁC')}
                dataSource={data?.items}
                loading={isLoading || isFetching}
                locale={{
                    emptyText: isError
                        ? <Empty description="Không tải được danh sách. Kiểm tra kết nối máy chủ rồi thử lại." />
                        : <Empty description="Không có người dùng phù hợp với bộ lọc" />,
                }}
                pagination={{
                    current: page,
                    pageSize: PAGE_SIZE,
                    total: data?.total ?? 0,
                    showSizeChanger: false,
                    onChange: setPage,
                    showTotal: (total, [from, to]) => `Hiển thị ${from}–${to} trong ${total} người dùng`,
                }}
                scroll={{ x: 900 }}
            />

            <EditUserModal
                user={editing}
                isSelf={!!editing && isSelf(editing)}
                canAssignSystemRole={canManageRoles}
                onClose={() => setEditing(null)}
            />
        </SectionCard>
    )
}