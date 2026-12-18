import { z } from 'zod'

export const storageLocationSchema = z.object({
    refrigeratorName: z
        .string({ message: 'Vui lòng nhập tên tủ' })
        .trim()
        .min(1, 'Vui lòng nhập tên tủ')
        .max(50, 'Tên tủ tối đa 50 ký tự'),
    shelfNumber: z
        .string({ message: 'Vui lòng nhập mã ngăn/kệ' })
        .trim()
        .min(1, 'Vui lòng nhập mã ngăn/kệ')
        .max(20, 'Mã ngăn/kệ tối đa 20 ký tự'),
    targetTemperature: z
        .number({ message: 'Vui lòng nhập nhiệt độ mục tiêu' })
        .min(-100, 'Nhiệt độ tối thiểu -100°C')
        .max(50, 'Nhiệt độ tối đa 50°C'),
    zone: z.enum(['QUARANTINE', 'RELEASED', 'DISPOSAL_HOLD'], {
        message: 'Vui lòng chọn phân khu lưu trữ',
    }),
    maxCapacity: z
        .number({ message: 'Sức chứa tối đa phải là số nguyên dương' })
        .int('Sức chứa tối đa phải là số nguyên')
        .min(1, 'Sức chứa tối đa tối thiểu 1 túi')
        .max(10000, 'Sức chứa tối đa tối đa 10.000 túi')
        .nullable()
        .optional(),
    isFull: z.boolean(),
    isActive: z.boolean(),
})

export type StorageLocationFormValues = z.infer<typeof storageLocationSchema>