import { axiosClient } from '@/services/axiosClient'

export interface CreateRoleRequest {
    roleCode: string
    roleName: string
    description: string | null
}

/** Khớp RoleDto của BE (POST /api/roles và PATCH /api/roles/{roleId}/status). */
export interface RoleDto {
    roleId: string
    roleCode: string
    roleName: string
    description: string | null
    isActive: boolean
    usersCount: number
}

export const rolesApi = {
    create: async (body: CreateRoleRequest): Promise<RoleDto> => {
        const { data } = await axiosClient.post('/api/roles', body)
        return data
    },

    updateStatus: async (
        roleId: string,
        isActive: boolean,
        force = false,
    ): Promise<RoleDto> => {
        const { data } = await axiosClient.patch(
            `/api/roles/${roleId}/status`,
            { isActive },
            { params: force ? { force: true } : undefined },
        )
        return data
    },
}
