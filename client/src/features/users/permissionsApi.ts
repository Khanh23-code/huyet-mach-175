import { axiosClient } from '@/services/axiosClient'

export interface PermissionDto {
    permissionId: string
    permissionCode: string
    permissionName: string
    moduleCode: string
    moduleName: string
    actionType: string
    description: string | null
    isAssigned: boolean
}

export interface RolePermissionsDto {
    roleId: string
    roleCode: string
    roleName: string
    description: string | null
    isActive: boolean
    usersCount: number
    assignedPermissionIds: string[]
    permissions: PermissionDto[]
}

export interface UpdateRolePermissionsRequest {
    permissionIds: string[]
}

export const permissionsApi = {
    getAll: async (): Promise<PermissionDto[]> => {
        const { data } = await axiosClient.get('/api/permissions')
        return data
    },

    getByRole: async (
        roleId: string,
    ): Promise<RolePermissionsDto> => {
        const { data } = await axiosClient.get(
            `/api/roles/${roleId}/permissions`,
        )
        return data
    },

    updateByRole: async (
        roleId: string,
        body: UpdateRolePermissionsRequest,
    ): Promise<RolePermissionsDto> => {
        const { data } = await axiosClient.put(
            `/api/roles/${roleId}/permissions`,
            body,
        )
        return data
    },
}
