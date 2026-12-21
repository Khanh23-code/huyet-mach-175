import { useMemo, useState } from 'react'
import { Alert, App, Button, Checkbox, Input, Space, Tooltip } from 'antd'
import {
    ArrowRightOutlined,
    CheckCircleOutlined,
    PauseCircleOutlined,
    PlusOutlined,
    SearchOutlined,
} from '@ant-design/icons'
import { useMutation, useQueryClient } from '@tanstack/react-query'

import { ACTIONS, SYSTEM_ROLE_CODES, findSodConflicts } from '@/config/rbac'
import { PERMISSIONS } from '@/config/permissions'
import { usePermission } from '@/features/auth/usePermission'
import Can from '@/features/auth/components/Can'
import { MODULE_LABEL_OVERRIDES, resolvePreset } from '@/config/permissionDefaults'
import type { RoleCode } from '@/types/user'
import { useRoles } from '../hooks'
import {
    useRolePermissions,
    useUpdateRolePermissions,
} from '../permissionsHooks'
import type { PermissionDto } from '../permissionsApi'
import { rolesApi } from '../rolesApi'
import CreateRoleModal from './CreateRoleModal'
import { parseApiError } from '@/services/apiError'
import { SectionCard, StatusPill } from '@/shared/components'

/** Vai trò hệ thống: BE chặn sửa quyền (RolesService.UpdateRolePermissionsAsync). Xem SYSTEM_ROLE_CODES. */

interface ModuleRow {
    code: string
    name: string
    description: string
    /** key = actionType viết hoa (VIEW, EDIT, APPROVE, CANCEL...) */
    byAction: Map<string, PermissionDto>
}

interface ActionColumn {
    key: string
    label: string
}

/** Gom danh sách permission phẳng từ API thành các dòng theo module. */
const groupByModule = (permissions: PermissionDto[]): ModuleRow[] => {
    const map = new Map<string, ModuleRow>()

    for (const p of permissions) {
        let row = map.get(p.moduleCode)
        if (!row) {
            const override = MODULE_LABEL_OVERRIDES[p.moduleCode]
            row = {
                code: p.moduleCode,
                name: override?.name ?? p.moduleName,
                description: override?.description ?? p.description ?? '',
                byAction: new Map(),
            }
            map.set(p.moduleCode, row)
        }
        row.byAction.set(p.actionType.toUpperCase(), p)
    }

    return [...map.values()]
}

/** Cột = các action thực sự tồn tại trong DB, theo thứ tự chuẩn của ACTIONS. */
const buildColumns = (permissions: PermissionDto[]): ActionColumn[] => {
    const present = new Set(permissions.map((p) => p.actionType.toUpperCase()))
    const knownKeys = new Set<string>(ACTIONS.map((a) => a.key))

    const known: ActionColumn[] = ACTIONS.filter((a) => present.has(a.key)).map(
        (a) => ({ key: a.key, label: a.label }),
    )
    const extra: ActionColumn[] = [...present]
        .filter((key) => !knownKeys.has(key))
        .map((key) => ({ key, label: key }))

    return [...known, ...extra]
}

const sameSet = (a: Set<string>, b: Set<string>) =>
    a.size === b.size && [...a].every((id) => b.has(id))

interface PermissionMatrixProps {
    onNavigateToUsers?: (roleCode: RoleCode) => void
}

export default function PermissionMatrix({ onNavigateToUsers }: PermissionMatrixProps = {}) {
    const { message, modal } = App.useApp()
    const { can } = usePermission()
    const queryClient = useQueryClient()

    const [roleId, setRoleId] = useState<string>()
    // Bản nháp gắn với 1 role cụ thể; đổi role thì bản nháp cũ tự bị bỏ qua.
    const [draft, setDraft] = useState<{ roleId: string; ids: Set<string> } | null>(null)
    const [filter, setFilter] = useState('')
    const [creatingRole, setCreatingRole] = useState(false)

    const rolesQuery = useRoles()
    const roles = rolesQuery.data
    const selectedRole = roles?.find((r) => r.id === roleId) ?? roles?.[0]

    const permissionsQuery = useRolePermissions(selectedRole?.id)
    const updatePermissions = useUpdateRolePermissions()
    const toggleRoleStatus = useMutation({
        mutationFn: ({ id, isActive, force }: { id: string; isActive: boolean; force?: boolean }) =>
            rolesApi.updateStatus(id, isActive, force),
        onSuccess: async (updated) => {
            await queryClient.invalidateQueries({ queryKey: ['roles'] })
            await queryClient.invalidateQueries({ queryKey: ['role-permissions', updated.roleId] })
            message.success(
                updated.isActive
                    ? `Đã kích hoạt lại vai trò ${updated.roleCode}`
                    : `Đã tạm ngưng vai trò ${updated.roleCode}`,
            )
        },
        onError: (err) => {
            message.error(parseApiError(err).message)
        },
    })

    const data = permissionsQuery.data
    const permissions = useMemo(() => data?.permissions ?? [], [data])
    const modules = useMemo(() => groupByModule(permissions), [permissions])
    const columns = useMemo(() => buildColumns(permissions), [permissions])

    const locked = !!selectedRole && SYSTEM_ROLE_CODES.includes(selectedRole.code)
    const roleIsActive = data?.isActive ?? selectedRole?.isActive ?? true

    const savedIds = useMemo(
        () => new Set(data?.assignedPermissionIds ?? []),
        [data],
    )

    const activeDraft =
        draft && draft.roleId === selectedRole?.id ? draft.ids : null
    const currentIds = activeDraft ?? savedIds
    const dirty =
        !locked && activeDraft !== null && !sameSet(activeDraft, savedIds)

    const sodConflicts = useMemo(() => {
        const selectedCodes = permissions
            .filter((p) => currentIds.has(p.permissionId))
            .map((p) => p.permissionCode)
        return findSodConflicts(selectedCodes)
    }, [permissions, currentIds])

    const hasSodConflict = sodConflicts.length > 0

    const readOnly =
        locked ||
        !can(PERMISSIONS.ROLES_EDIT) ||
        !selectedRole ||
        permissionsQuery.isLoading ||
        permissionsQuery.isError ||
        updatePermissions.isPending

    const keyword = filter.trim().toLowerCase()
    const rows = modules.filter((m) =>
        `${m.code} ${m.name} ${m.description}`.toLowerCase().includes(keyword),
    )

    const mutateDraft = (apply: (next: Set<string>) => void) => {
        if (!selectedRole) return
        const next = new Set(currentIds)
        apply(next)
        setDraft({ roleId: selectedRole.id, ids: next })
    }

    const togglePermission = (permissionId: string, checked: boolean) =>
        mutateDraft((next) => {
            if (checked) next.add(permissionId)
            else next.delete(permissionId)
        })

    const toggleModule = (row: ModuleRow, checked: boolean) =>
        mutateDraft((next) => {
            for (const p of row.byAction.values()) {
                if (checked) next.add(p.permissionId)
                else next.delete(p.permissionId)
            }
        })

    const selectRole = (id: string) => {
        if (id === selectedRole?.id) return

        if (!dirty) {
            setRoleId(id)
            return
        }

        modal.confirm({
            title: 'Bỏ các thay đổi chưa lưu?',
            content: 'Các thay đổi phân quyền của vai trò hiện tại sẽ bị mất.',
            okText: 'Bỏ thay đổi',
            cancelText: 'Ở lại',
            onOk: () => {
                setDraft(null)
                setRoleId(id)
            },
        })
    }

    const preset = selectedRole
        ? resolvePreset(selectedRole.code, permissions)
        : null

    const applyPreset = () => {
        if (!selectedRole || !preset) return
        setDraft({ roleId: selectedRole.id, ids: preset })
        message.info('Đã áp dụng mẫu mặc định. Kiểm tra lại rồi bấm "Lưu thay đổi".')
    }

    const handleToggleRoleStatus = () => {
        if (!selectedRole || locked) return
        const nextActive = !roleIsActive
        const usersCount = data?.usersCount ?? 0

        if (nextActive) {
            modal.confirm({
                title: `Kích hoạt lại vai trò ${selectedRole.code}?`,
                content: `Vai trò "${selectedRole.name}" sẽ hoạt động trở lại và có thể được gán cho tài khoản nhân viên.`,
                okText: 'Kích hoạt lại',
                cancelText: 'Hủy',
                onOk: () =>
                    toggleRoleStatus.mutateAsync({
                        id: selectedRole.id,
                        isActive: true,
                    }),
            })
            return
        }

        modal.confirm({
            title: `Tạm ngưng vai trò ${selectedRole.code}?`,
            content:
                usersCount > 0
                    ? `Vai trò "${selectedRole.name}" đang được gán cho ${usersCount} tài khoản. Khi tạm ngưng, toàn bộ phiên đăng nhập của các tài khoản này sẽ bị thu hồi để đảm bảo an toàn phân quyền.`
                    : `Vai trò "${selectedRole.name}" sẽ chuyển sang trạng thái tạm ngưng và không thể gán cho tài khoản mới.`,
            okText: usersCount > 0 ? 'Xác nhận tạm ngưng' : 'Tạm ngưng',
            okButtonProps: { danger: true },
            cancelText: 'Hủy',
            onOk: () =>
                toggleRoleStatus.mutateAsync({
                    id: selectedRole.id,
                    isActive: false,
                    force: usersCount > 0,
                }),
        })
    }

    const save = async () => {
        if (!selectedRole || !dirty || hasSodConflict) return

        try {
            await updatePermissions.mutateAsync({
                roleId: selectedRole.id,
                permissionIds: [...currentIds].sort(),
            })
            setDraft(null)
            message.success(`Đã lưu phân quyền cho vai trò ${selectedRole.code}`)
        } catch (e) {
            message.error(parseApiError(e).message)
        }
    }

    const roleLabel = selectedRole
        ? selectedRole.name
        : ''

    return (
        <>
            <div className="um-rolebar">
                {rolesQuery.isLoading && <p>Đang tải vai trò...</p>}
                {rolesQuery.isError && <p>Không thể tải danh sách vai trò.</p>}

                <div className="um-rolebar__chips">
                    {roles?.map((r) => (
                        <button
                            key={r.id}
                            type="button"
                            className={`um-chip ${r.id === selectedRole?.id ? 'is-active' : ''} ${!r.isActive ? 'is-inactive' : ''}`}
                            onClick={() => selectRole(r.id)}
                        >
                            <span>{r.code}</span>
                            {!r.isActive && <span className="um-chip__tag">Tạm ngưng</span>}
                        </button>
                    ))}
                </div>

                <Can do={PERMISSIONS.ROLES_EDIT}>
                    <Button
                        type="dashed"
                        icon={<PlusOutlined />}
                        onClick={() => setCreatingRole(true)}
                    >
                        Thêm vai trò mới
                    </Button>
                </Can>

            </div>

            <SectionCard
                eyebrow="RBAC theo phân hệ"
                title={
                    <Space size={8} wrap>
                        <span>Chi tiết quyền hạn của vai trò: {roleLabel}</span>
                        {selectedRole && !roleIsActive && (
                            <StatusPill tone="danger">Đang tạm ngưng</StatusPill>
                        )}
                    </Space>
                }
                subtitle={
                    <Tooltip title={selectedRole ? `Xem danh sách tài khoản thuộc vai trò ${roleLabel}` : undefined}>
                        <button
                            type="button"
                            className="um-pill--btn"
                            onClick={() => {
                                if (selectedRole?.code) {
                                    onNavigateToUsers?.(selectedRole.code as RoleCode)
                                }
                            }}
                        >
                            <span>{data?.usersCount ?? '–'} tài khoản được gán vai trò này</span>
                            <ArrowRightOutlined style={{ fontSize: 11 }} />
                        </button>
                    </Tooltip>
                }
                extra={
                    <Space wrap size={8}>
                        {selectedRole && !locked && (
                            <Can do={PERMISSIONS.ROLES_EDIT}>
                                <Button
                                    danger={roleIsActive}
                                    type={roleIsActive ? 'default' : 'primary'}
                                    icon={roleIsActive ? <PauseCircleOutlined /> : <CheckCircleOutlined />}
                                    loading={toggleRoleStatus.isPending}
                                    onClick={handleToggleRoleStatus}
                                >
                                    {roleIsActive ? 'Tạm ngưng vai trò' : 'Kích hoạt lại vai trò'}
                                </Button>
                            </Can>
                        )}
                        <Input
                            allowClear
                            prefix={<SearchOutlined />}
                            placeholder="Lọc phân hệ..."
                            value={filter}
                            onChange={(e) => setFilter(e.target.value)}
                            style={{ width: 240 }}
                        />
                    </Space>
                }
                noPadding
            >
                {locked && (
                    <Alert
                        type="info"
                        showIcon
                        className="um-matrix-alert"
                        message="Đây là vai trò hệ thống, quyền hạn bị khóa và không thể chỉnh sửa."
                    />
                )}

                {!locked && selectedRole && !roleIsActive && (
                    <Alert
                        type="warning"
                        showIcon
                        className="um-matrix-alert"
                        message="Vai trò này đang tạm ngưng hoạt động"
                        description="Tài khoản không thể được gán vai trò đang tạm ngưng và mọi quyền thuộc vai trò này tạm thời không có hiệu lực. Bấm 'Kích hoạt lại vai trò' để mở lại."
                    />
                )}

                {hasSodConflict && (
                    <Alert
                        type="error"
                        showIcon
                        className="um-matrix-alert"
                        message="Vi phạm quy tắc Phân tách nhiệm vụ (SoD - Maker & Checker)"
                        description={
                            <ul style={{ margin: '4px 0 0', paddingLeft: 18 }}>
                                {sodConflicts.map((c) => (
                                    <li key={`${c.maker}-${c.checker}`}>
                                        <strong>
                                            {c.maker} + {c.checker}
                                        </strong>
                                        : {c.reason}
                                    </li>
                                ))}
                            </ul>
                        }
                    />
                )}

                {permissionsQuery.isLoading && <p style={{ padding: '16px 24px', margin: 0 }}>Đang tải phân quyền...</p>}
                {permissionsQuery.isError && (
                    <p style={{ padding: '16px 24px', margin: 0 }}>Không thể tải phân quyền. Vui lòng thử lại.</p>
                )}

                <div className="um-matrix-wrap">
                    <table className="um-matrix">
                        <thead>
                        <tr>
                            <th>PHÂN HỆ NGHIỆP VỤ</th>
                            <th>MÔ TẢ PHẠM VI</th>
                            {columns.map((c) => (
                                <th key={c.key} className="um-matrix__c">
                                    {c.label.toUpperCase()}
                                </th>
                            ))}
                            <th className="um-matrix__c">TẤT CẢ</th>
                        </tr>
                        </thead>

                        <tbody>
                        {rows.map((row) => {
                            const rowPerms = [...row.byAction.values()]
                            const checkedCount = rowPerms.filter((p) =>
                                currentIds.has(p.permissionId),
                            ).length

                            return (
                                <tr key={row.code}>
                                    <td>
                                        <strong>
                                            {row.code} – {row.name}
                                        </strong>
                                    </td>
                                    <td className="um-muted">{row.description}</td>

                                    {columns.map((c) => {
                                        const p = row.byAction.get(c.key)

                                        return (
                                            <td key={c.key} className="um-matrix__c">
                                                {p ? (
                                                    <Tooltip title={p.permissionName}>
                                                        <Checkbox
                                                            checked={currentIds.has(p.permissionId)}
                                                            disabled={readOnly}
                                                            onChange={(e) =>
                                                                togglePermission(
                                                                    p.permissionId,
                                                                    e.target.checked,
                                                                )
                                                            }
                                                            aria-label={`${row.name} – ${c.label}`}
                                                        />
                                                    </Tooltip>
                                                ) : (
                                                    <span className="um-muted">–</span>
                                                )}
                                            </td>
                                        )
                                    })}

                                    <td className="um-matrix__c">
                                        <Checkbox
                                            checked={
                                                rowPerms.length > 0 &&
                                                checkedCount === rowPerms.length
                                            }
                                            indeterminate={
                                                checkedCount > 0 &&
                                                checkedCount < rowPerms.length
                                            }
                                            disabled={readOnly}
                                            onChange={(e) =>
                                                toggleModule(row, e.target.checked)
                                            }
                                            aria-label={`${row.name} – tất cả`}
                                        />
                                    </td>
                                </tr>
                            )
                        })}

                        {rows.length === 0 && !permissionsQuery.isLoading && (
                            <tr>
                                <td
                                    colSpan={3 + columns.length}
                                    className="um-muted um-matrix__empty"
                                >
                                    Không có phân hệ phù hợp
                                </td>
                            </tr>
                        )}
                        </tbody>
                    </table>
                </div>

                <footer className="um-legend">
                    <span>
                        <i className="um-dot um-dot--on" /> Cho phép
                    </span>
                    <span>
                        <i className="um-dot" /> Từ chối truy cập
                    </span>
                    <span>– Phân hệ không có thao tác này</span>
                </footer>
            </SectionCard>

            <Can do={PERMISSIONS.ROLES_EDIT}>
                <div className="um-savebar">
                <span>
                    {dirty ? 'Có thay đổi chưa lưu' : 'Không có thay đổi chưa lưu'}
                </span>

                    <Button disabled={readOnly || !preset} onClick={applyPreset}>
                        Áp dụng mẫu mặc định
                    </Button>

                    <Button disabled={!dirty || updatePermissions.isPending} onClick={() => setDraft(null)}>
                        Hoàn tác
                    </Button>

                    <Button
                        type="primary"
                        size="large"
                        disabled={!dirty || readOnly || hasSodConflict}
                        loading={updatePermissions.isPending}
                        onClick={save}
                    >
                        Lưu thay đổi
                    </Button>
                </div>

            </Can>

            <CreateRoleModal
                open={creatingRole}
                onClose={() => setCreatingRole(false)}
                onCreated={(r) => {
                    // Không tự chuyển role nếu đang có thay đổi chưa lưu.
                    if (!dirty) setRoleId(r.roleId)
                }}
            />
        </>
    )
}