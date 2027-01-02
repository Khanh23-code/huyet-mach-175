import { useState, useMemo, useEffect } from 'react'
import { useNavigate, useSearchParams } from 'react-router-dom'
import {
    Alert,
    Checkbox,
    Table,
    Input,
    Button,
    Select,
    Form,
    InputNumber,
    Tag,
    message,
    Dropdown,
} from 'antd'
import type { ColumnsType } from 'antd/es/table'
import {
    SearchOutlined,
    FilterOutlined,
    ScanOutlined,
    RightOutlined,
    SyncOutlined,
    CloseCircleOutlined,
    PlusOutlined,
    DeleteOutlined,
} from '@ant-design/icons'
import {
    BloodGroupTag,
    PageContainer,
    PageHeader,
    SectionCard,
    StatusPill,
    UrgencyTag,
} from '@/shared/components'
import {
    useClinicalRequests,
    useCreateBloodRequest,
    useUpdateDraftRequest,
    useSubmitDraftRequest,
    usePendingHandoverSessions,
    useComponentTypes,
} from '../hooks'
import { RequestStatusStepper } from '../components/RequestStatusStepper'
import { SelectPatientHisModal } from '../components/SelectPatientHisModal'
import { ConfirmSendRequestModal, type ConfirmSendRequestData } from '../components/ConfirmSendRequestModal'
import { BloodRequestDetailDrawer } from '../components/BloodRequestDetailDrawer'
import { ClinicalReturnCreatePanel } from '../components/ClinicalReturnCreatePanel'
import { getUrgencyMeta, getStatusMeta, getIssuanceModeMeta } from '../format'
import { formatBloodGroup, tryParseBloodGroup } from '@/shared/formatters/medical'
import {
    formatMl,
    getDefaultVolumeForComponent,
    getPresetsForComponent,
    MAX_REQUESTED_VOLUME_ML,
    MIN_REQUESTED_VOLUME_ML,
    PEDIATRIC_REQUEST_THRESHOLD_ML,
} from '@/shared/utils/volumePolicy'
import { useQueryClient } from '@tanstack/react-query'
import { useCurrentUser } from '@/features/auth/useCurrentUser'
import { usePermission } from '@/features/auth/usePermission'
import { PERMISSIONS } from '@/config/permissions'
import { BLOOD_GROUPS_DISPLAY } from '@/shared/constants/medical'
import type {
    BloodRequestDetailDto,
    ClinicalBloodRequestDto,
    IssuanceMode,
    PatientDto,
    UpdateBloodRequestDto,
    UrgencyLevel,
} from '../types'
import './ClinicalBloodRequestsPage.css'

type ConfirmSubmitContext =
    | { mode: 'create' }
    | { mode: 'edit-and-submit'; draftId: string; requestCode: string }
    | { mode: 'submit-draft'; draftId: string; requestCode: string }

export default function ClinicalBloodRequestsPage() {
    const navigate = useNavigate()
    const [searchParams] = useSearchParams()
    const queryClient = useQueryClient()
    const { displayName, user } = useCurrentUser()
    const { can, canAny } = usePermission()

    const canViewRequests = can(PERMISSIONS.BLOOD_REQUEST_VIEW)
    const canEditRequests = can(PERMISSIONS.BLOOD_REQUEST_EDIT)
    const canReceiveOrTransfuse = canAny([PERMISSIONS.BLOOD_HANDOVER_EDIT, PERMISSIONS.TRANSFUSION_EDIT])
    const canCreateReturns = can(PERMISSIONS.BLOOD_RETURN_EDIT)

    const requestedTab = searchParams.get('tab')
    const initialTab: 'list' | 'create' | 'returns' =
        requestedTab === 'returns' && canCreateReturns
            ? 'returns'
            : requestedTab === 'create' && canEditRequests
              ? 'create'
              : 'list'

    // Tab active: 'list' | 'create' | 'returns' (Nhận bàn giao điều hướng sang màn hình riêng /clinical/handovers)
    const [activeTab, setActiveTab] = useState<'list' | 'create' | 'returns'>(initialTab)

    useEffect(() => {
        if (activeTab === 'create' && !canEditRequests) {
            setActiveTab('list')
        } else if (activeTab === 'returns' && !canCreateReturns) {
            setActiveTab('list')
        }
    }, [activeTab, canEditRequests, canCreateReturns])

    // Filter state cho tab Danh sách
    const [searchKeyword, setSearchKeyword] = useState('')
    const [urgencyFilter, setUrgencyFilter] = useState<string | undefined>()
    const [statusFilter, setStatusFilter] = useState<string | undefined>()
    const [filterDropdownOpen, setFilterDropdownOpen] = useState(false)
    const [pageNumber, setPageNumber] = useState(1)
    const [pageSize, setPageSize] = useState(10)

    // Query danh sách phiếu (chỉ gọi lần đầu khi vào tab Danh sách trong phiên)
    const {
        data: requestPage,
        isLoading: isRequestsLoading,
        isFetching: isRequestsFetching,
        refetch: refetchRequests,
    } = useClinicalRequests(
        {
            search: searchKeyword.trim() || undefined,
            urgencyLevel: urgencyFilter,
            status: statusFilter,
            pageNumber,
            pageSize,
        },
        { enabled: canViewRequests && activeTab === 'list' },
    )

    const {
        data: pendingSessions,
        refetch: refetchPendingSessions,
    } = usePendingHandoverSessions(undefined, {
        enabled: canViewRequests && canReceiveOrTransfuse,
        refetchInterval: 15000,
    })
    const pendingCount = pendingSessions?.length || 0

    // Component types
    const { data: componentTypes = [] } = useComponentTypes()

    // Form tạo mới / chỉnh sửa phiếu (W3.1)
    const [form] = Form.useForm()
    const watchedFormItems = Form.useWatch('items', form) as
        | Array<{ componentTypeId?: string; requestedVolumeMl?: number }>
        | undefined
    const watchedUrgency = Form.useWatch('urgencyLevel', form) as UrgencyLevel | undefined
    const watchedBloodGroup = Form.useWatch('bloodGroup', form) as string | undefined
    const watchedIssuanceMode = Form.useWatch('issuanceMode', form) as IssuanceMode | undefined
    const [selectedPatient, setSelectedPatient] = useState<PatientDto | null>(null)
    const [editingDraft, setEditingDraft] = useState<BloodRequestDetailDto | null>(null)
    const [draftToLoad, setDraftToLoad] = useState<BloodRequestDetailDto | null>(null)
    const [shouldResetCreateForm, setShouldResetCreateForm] = useState(false)

    const createMutation = useCreateBloodRequest()
    const updateDraftMutation = useUpdateDraftRequest()
    const submitDraftMutation = useSubmitDraftRequest()
    const isSubmittingRequest =
        createMutation.isPending || updateDraftMutation.isPending || submitDraftMutation.isPending

    const defaultRequestItem = () => {
        const firstComp = componentTypes[0]
        return {
            componentTypeId: firstComp?.componentTypeId,
            requestedVolumeMl: getDefaultVolumeForComponent(firstComp?.typeCode),
        }
    }

    const resetCreateFormNow = () => {
        form.resetFields()
        form.setFieldsValue({
            urgencyLevel: 'URGENT',
            issuanceMode: 'FULL_CROSSMATCH',
            hasRecentTransfusionOrPregnancy: false,
            items: [defaultRequestItem()],
        })
        setSelectedPatient(null)
        setEditingDraft(null)
    }

    useEffect(() => {
        if (activeTab !== 'create') return

        if (shouldResetCreateForm) {
            const firstComp = componentTypes[0]
            form.resetFields()
            form.setFieldsValue({
                urgencyLevel: 'URGENT',
                issuanceMode: 'FULL_CROSSMATCH',
                hasRecentTransfusionOrPregnancy: false,
                items: [
                    {
                        componentTypeId: firstComp?.componentTypeId,
                        requestedVolumeMl: getDefaultVolumeForComponent(firstComp?.typeCode),
                    },
                ],
            })
            setSelectedPatient(null)
            setEditingDraft(null)
            setShouldResetCreateForm(false)
            return
        }

        if (draftToLoad) {
            const hasBloodGroup = Boolean(draftToLoad.patientBloodType && draftToLoad.patientRh)
            const bloodGroupStr = hasBloodGroup
                ? formatBloodGroup(draftToLoad.patientBloodType, draftToLoad.patientRh)
                : undefined
            const loadedItems =
                draftToLoad.items.length > 0
                    ? draftToLoad.items.map((i) => ({
                          componentTypeId: i.componentTypeId,
                          requestedVolumeMl:
                              i.requestedVolumeMl > 0
                                  ? i.requestedVolumeMl
                                  : getDefaultVolumeForComponent(i.componentCode) * Math.max(1, i.requestedUnits),
                      }))
                    : [
                          {
                              componentTypeId: componentTypes[0]?.componentTypeId,
                              requestedVolumeMl: getDefaultVolumeForComponent(componentTypes[0]?.typeCode),
                          },
                      ]

            const patientObj: PatientDto = {
                patientId: draftToLoad.patientId || '',
                patientCode: draftToLoad.patientCode,
                fullName: draftToLoad.patientName,
                dateOfBirth: draftToLoad.patientDateOfBirth ?? null,
                gender: draftToLoad.patientGender ?? null,
                confirmedBloodType: draftToLoad.patientBloodType ?? null,
                confirmedRh: draftToLoad.patientRh ?? null,
                confirmedBloodGroupDisplay: bloodGroupStr ?? null,
                hasIrregularAntibody: false,
                historyNotes: draftToLoad.diagnosis || null,
                createdAt: draftToLoad.createdAt,
            }
            setSelectedPatient(patientObj)
            form.setFieldsValue({
                patientDisplay: `${draftToLoad.patientName} - ${draftToLoad.patientCode}`,
                bloodGroup: bloodGroupStr,
                items: loadedItems,
                urgencyLevel: draftToLoad.urgencyLevel,
                issuanceMode: draftToLoad.issuanceMode || 'FULL_CROSSMATCH',
                hasRecentTransfusionOrPregnancy: Boolean(draftToLoad.hasRecentTransfusionOrPregnancy),
                physicianEmergencyApproval: draftToLoad.physicianEmergencyApproval || '',
                diagnosis: draftToLoad.diagnosis || '',
            })
            setDraftToLoad(null)
            return
        }

        const currentItems = form.getFieldValue('items') as
            | Array<{ componentTypeId?: string; requestedVolumeMl?: number }>
            | undefined
        if (componentTypes.length > 0 && (!currentItems || currentItems.length === 0)) {
            form.setFieldsValue({
                items: [
                    {
                        componentTypeId: componentTypes[0].componentTypeId,
                        requestedVolumeMl: getDefaultVolumeForComponent(componentTypes[0].typeCode),
                    },
                ],
            })
        } else if (componentTypes.length > 0 && currentItems && !currentItems[0]?.componentTypeId) {
            form.setFieldsValue({
                items: currentItems.map((it, idx) =>
                    idx === 0
                        ? {
                              ...it,
                              componentTypeId: componentTypes[0].componentTypeId,
                              requestedVolumeMl:
                                  it.requestedVolumeMl ??
                                  getDefaultVolumeForComponent(componentTypes[0].typeCode),
                          }
                        : it,
                ),
            })
        }
    }, [activeTab, shouldResetCreateForm, draftToLoad, componentTypes, form])

    // Modal state
    const [isHisModalOpen, setIsHisModalOpen] = useState(false)
    const [isConfirmModalOpen, setIsConfirmModalOpen] = useState(false)
    const [confirmData, setConfirmData] = useState<ConfirmSendRequestData | null>(null)
    const [confirmContext, setConfirmContext] = useState<ConfirmSubmitContext | null>(null)

    // Drawer state
    const [selectedRequestId, setSelectedRequestId] = useState<string | null>(null)
    const [isDrawerOpen, setIsDrawerOpen] = useState(false)

    // Xử lý khi chọn bệnh nhân từ hồ sơ bệnh nhân
    const handleSelectPatient = (patient: PatientDto) => {
        setSelectedPatient(patient)
        const displayVal = `${patient.fullName} - ${patient.patientCode}`
        const currentUrgency = form.getFieldValue('urgencyLevel') as UrgencyLevel | undefined
        const nextFields: Record<string, unknown> = {
            patientDisplay: displayVal,
            bloodGroup: patient.confirmedBloodGroupDisplay || undefined,
        }
        if (!patient.confirmedBloodGroupDisplay && currentUrgency === 'EMERGENCY') {
            nextFields.issuanceMode = 'EMERGENCY_BYPASS'
            if (!form.getFieldValue('physicianEmergencyApproval') && displayName) {
                nextFields.physicianEmergencyApproval = displayName
            }
        }
        form.setFieldsValue(nextFields)
    }

    const handleUrgencyChange = (nextUrgency: UrgencyLevel) => {
        const currentMode = form.getFieldValue('issuanceMode') as IssuanceMode | undefined
        const currentBg = form.getFieldValue('bloodGroup') as string | undefined
        if (nextUrgency === 'ROUTINE') {
            form.setFieldValue('issuanceMode', 'FULL_CROSSMATCH')
        } else if (nextUrgency === 'URGENT' && currentMode === 'EMERGENCY_BYPASS') {
            form.setFieldValue('issuanceMode', 'URGENT_PENDING_AHG')
        } else if (nextUrgency === 'EMERGENCY' && !currentBg) {
            form.setFieldValue('issuanceMode', 'EMERGENCY_BYPASS')
            if (!form.getFieldValue('physicianEmergencyApproval') && displayName) {
                form.setFieldValue('physicianEmergencyApproval', displayName)
            }
        }
    }

    const handleBloodGroupChange = (nextBg?: string) => {
        const currentUrgency = form.getFieldValue('urgencyLevel') as UrgencyLevel | undefined
        if (!nextBg && currentUrgency === 'EMERGENCY') {
            form.setFieldValue('issuanceMode', 'EMERGENCY_BYPASS')
            if (!form.getFieldValue('physicianEmergencyApproval') && displayName) {
                form.setFieldValue('physicianEmergencyApproval', displayName)
            }
        }
    }

    const handleIssuanceModeChange = (nextMode: IssuanceMode) => {
        if (nextMode === 'EMERGENCY_BYPASS' && !form.getFieldValue('physicianEmergencyApproval') && displayName) {
            form.setFieldValue('physicianEmergencyApproval', displayName)
        }
    }

    const extractValidatedItems = (
        rawItems?: Array<{ componentTypeId?: string; requestedVolumeMl?: number }>,
    ): Array<{ componentTypeId: string; requestedVolumeMl: number }> | null => {
        const list = (rawItems ?? []).filter((it) => it && it.componentTypeId)
        if (list.length === 0) {
            message.warning('Vui lòng chọn ít nhất một chế phẩm máu.')
            return null
        }

        const seen = new Set<string>()
        const normalized: Array<{ componentTypeId: string; requestedVolumeMl: number }> = []
        for (const row of list) {
            const id = row.componentTypeId!
            if (seen.has(id)) {
                message.warning('Mỗi loại chế phẩm chỉ được chọn một dòng trên cùng một phiếu.')
                return null
            }
            const volumeMl = Number(row.requestedVolumeMl)
            if (
                !Number.isFinite(volumeMl) ||
                volumeMl < MIN_REQUESTED_VOLUME_ML ||
                volumeMl > MAX_REQUESTED_VOLUME_ML
            ) {
                message.warning(
                    `Thể tích yêu cầu mỗi chế phẩm phải nằm trong khoảng ${MIN_REQUESTED_VOLUME_ML}–${MAX_REQUESTED_VOLUME_ML} ml.`,
                )
                return null
            }
            seen.add(id)
            normalized.push({
                componentTypeId: id,
                requestedVolumeMl: Math.round(volumeMl),
            })
        }
        return normalized
    }

    const buildRequestPayload = (
        values: any,
        patient: PatientDto,
        isDraft: boolean,
    ): UpdateBloodRequestDto | null => {
        const urgencyLevel = values.urgencyLevel as UrgencyLevel
        const rawBloodGroup = values.bloodGroup as string | undefined
        let bloodType = null as UpdateBloodRequestDto['patientBloodType']
        let rhFactor = null as UpdateBloodRequestDto['patientRh']

        if (rawBloodGroup) {
            const parsedBloodGroup = tryParseBloodGroup(rawBloodGroup)
            if (!parsedBloodGroup) {
                message.error('Nhóm máu người bệnh không hợp lệ. Vui lòng kiểm tra lại.')
                return null
            }
            bloodType = parsedBloodGroup.bloodType
            rhFactor = parsedBloodGroup.rhFactor
        } else if (urgencyLevel !== 'EMERGENCY') {
            message.error('Vui lòng chọn nhóm máu người bệnh (chỉ phiếu Cấp cứu mới được để trống).')
            return null
        }

        const issuanceMode = (values.issuanceMode ||
            (!bloodType && urgencyLevel === 'EMERGENCY' ? 'EMERGENCY_BYPASS' : 'FULL_CROSSMATCH')) as IssuanceMode
        const physicianEmergencyApproval = (values.physicianEmergencyApproval as string | undefined)?.trim() || null

        if (!isDraft && issuanceMode === 'EMERGENCY_BYPASS' && (!physicianEmergencyApproval || physicianEmergencyApproval.length < 3)) {
            message.error('Vui lòng nhập họ tên bác sĩ xác nhận cấp máu tối khẩn.')
            return null
        }

        const items = extractValidatedItems(values.items)
        if (!items) return null

        return {
            patientId: patient.patientId || null,
            patientCode: patient.patientCode,
            patientName: patient.fullName,
            patientGender: patient.gender ?? null,
            patientDateOfBirth: patient.dateOfBirth ?? null,
            patientBloodType: bloodType,
            patientRh: rhFactor,
            urgencyLevel,
            hasRecentTransfusionOrPregnancy: Boolean(values.hasRecentTransfusionOrPregnancy),
            issuanceMode,
            physicianEmergencyApproval,
            diagnosis: values.diagnosis,
            items,
        }
    }

    // Xử lý lưu nháp phiếu yêu cầu (tạo mới hoặc cập nhật phiếu DRAFT gốc)
    const handleSaveDraft = async () => {
        if (isSubmittingRequest) return
        if (!canEditRequests) {
            message.error('Bạn không có quyền lập hoặc chỉnh sửa phiếu yêu cầu máu.')
            return
        }

        try {
            const values = await form.validateFields()
            if (!selectedPatient) {
                message.warning('Vui lòng chọn hồ sơ bệnh nhân trước khi lưu nháp.')
                return
            }

            const dto = buildRequestPayload(values, selectedPatient, true)
            if (!dto) return

            if (editingDraft) {
                const updated = await updateDraftMutation.mutateAsync({
                    id: editingDraft.requestId,
                    dto,
                })
                message.success(`Đã cập nhật phiếu nháp ${updated.requestCode}`)
            } else {
                await createMutation.mutateAsync({
                    ...dto,
                    isDraft: true,
                })
            }

            resetCreateFormNow()
            setActiveTab('list')
        } catch {
            // Validation or mutation error
        }
    }

    // Xử lý xem lại trước khi gửi (tạo mới hoặc gửi phiếu DRAFT đang chỉnh sửa)
    const handleReviewAndSend = async () => {
        if (isSubmittingRequest) return
        if (!canEditRequests) {
            message.error('Bạn không có quyền lập hoặc gửi phiếu yêu cầu máu.')
            return
        }

        try {
            const values = await form.validateFields()
            if (!selectedPatient) {
                message.warning('Vui lòng chọn hồ sơ bệnh nhân.')
                return
            }

            const dto = buildRequestPayload(values, selectedPatient, false)
            if (!dto) return

            const confirmItems = dto.items.map((it) => {
                const comp = componentTypes.find((c) => c.componentTypeId === it.componentTypeId)
                return {
                    componentName: comp?.typeName || 'Chế phẩm máu',
                    volumeMl: it.requestedVolumeMl,
                }
            })
            const totalVolumeMl = confirmItems.reduce((sum, it) => sum + it.volumeMl, 0)

            setConfirmContext(
                editingDraft
                    ? {
                          mode: 'edit-and-submit',
                          draftId: editingDraft.requestId,
                          requestCode: editingDraft.requestCode,
                      }
                    : { mode: 'create' },
            )
            setConfirmData({
                requestCode: editingDraft?.requestCode,
                patientName: selectedPatient.fullName,
                patientCode: selectedPatient.patientCode,
                bloodGroup: values.bloodGroup || 'Chưa rõ (Cấp cứu)',
                componentName: confirmItems[0]?.componentName || 'Chế phẩm máu',
                totalVolumeMl,
                items: confirmItems,
                urgencyLevel: dto.urgencyLevel,
                issuanceMode: dto.issuanceMode,
                physicianEmergencyApproval: dto.physicianEmergencyApproval,
                doctorName: editingDraft?.doctorName || displayName || 'Bác sĩ điều trị',
                departmentName:
                    editingDraft?.departmentName || (user as any)?.departmentName || 'Khoa Điều trị',
            })
            setIsConfirmModalOpen(true)
        } catch {
            // Validation error
        }
    }

    // Xác nhận gửi chính thức phiếu yêu cầu
    const handleConfirmSubmit = async () => {
        if (isSubmittingRequest || !confirmContext) return

        try {
            if (confirmContext.mode === 'submit-draft') {
                await submitDraftMutation.mutateAsync(confirmContext.draftId)
                if (editingDraft?.requestId === confirmContext.draftId) {
                    setEditingDraft(null)
                    setSelectedPatient(null)
                    setShouldResetCreateForm(true)
                }
                setIsConfirmModalOpen(false)
                setConfirmContext(null)
                setConfirmData(null)
                return
            }

            if (!selectedPatient) return
            const values = form.getFieldsValue()
            const dto = buildRequestPayload(values, selectedPatient, false)
            if (!dto) return

            if (confirmContext.mode === 'edit-and-submit') {
                if (!editingDraft || editingDraft.requestId !== confirmContext.draftId) return
                const updated = await updateDraftMutation.mutateAsync({
                    id: confirmContext.draftId,
                    dto,
                })
                setEditingDraft(updated)
                await submitDraftMutation.mutateAsync(confirmContext.draftId)
            } else {
                await createMutation.mutateAsync({
                    ...dto,
                    isDraft: false,
                })
            }

            setIsConfirmModalOpen(false)
            setConfirmContext(null)
            setConfirmData(null)
            resetCreateFormNow()
            setActiveTab('list')
        } catch {
            // Handled in mutation onError
        }
    }

    // Xử lý khi chọn "Tiếp tục chỉnh sửa" từ chi tiết phiếu DRAFT
    const handleEditDraft = (draft: BloodRequestDetailDto) => {
        if (draft.status !== 'DRAFT') return
        setIsDrawerOpen(false)
        setSelectedRequestId(null)
        setShouldResetCreateForm(false)
        setEditingDraft(draft)
        setDraftToLoad(draft)
        setActiveTab('create')
    }

    // Hủy chỉnh sửa phiếu nháp để quay về chế độ lập phiếu mới
    const handleCancelEditDraft = () => {
        resetCreateFormNow()
    }

    // Xử lý khi chọn "Gửi phiếu ngay" từ chi tiết phiếu DRAFT (không đụng tới form đang unmount)
    const handleSubmitDraft = (draft: BloodRequestDetailDto) => {
        if (isSubmittingRequest || draft.status !== 'DRAFT') return
        setIsDrawerOpen(false)
        setSelectedRequestId(null)
        const bloodGroupStr =
            draft.patientBloodType && draft.patientRh
                ? formatBloodGroup(draft.patientBloodType, draft.patientRh)
                : 'Chưa rõ (Cấp cứu)'
        const item = draft.items[0]

        setConfirmContext({
            mode: 'submit-draft',
            draftId: draft.requestId,
            requestCode: draft.requestCode,
        })
        setConfirmData({
            requestCode: draft.requestCode,
            patientName: draft.patientName,
            patientCode: draft.patientCode,
            bloodGroup: bloodGroupStr,
            componentName: item?.componentName || 'Chế phẩm máu',
            totalVolumeMl: draft.totalRequestedVolumeMl || item?.requestedVolumeMl || 250,
            items: draft.items.map((it) => ({
                componentName: it.componentName || 'Chế phẩm máu',
                volumeMl: it.requestedVolumeMl,
            })),
            urgencyLevel: draft.urgencyLevel,
            issuanceMode: draft.issuanceMode,
            physicianEmergencyApproval: draft.physicianEmergencyApproval,
            doctorName: draft.doctorName || displayName || 'Bác sĩ điều trị',
            departmentName: draft.departmentName || (user as any)?.departmentName || 'Khoa Điều trị',
        })
        setIsConfirmModalOpen(true)
    }

    // Reset toàn bộ bộ lọc
    const handleResetAllFilters = () => {
        setSearchKeyword('')
        setUrgencyFilter(undefined)
        setStatusFilter(undefined)
        setPageNumber(1)
        setFilterDropdownOpen(false)
    }

    const hasActiveFilter = Boolean(urgencyFilter || statusFilter || searchKeyword.trim())

    // Bảng danh sách phiếu yêu cầu (Tab Danh sách phiếu)
    const requestColumns: ColumnsType<ClinicalBloodRequestDto> = useMemo(
        () => [
            {
                title: 'MÃ PHIẾU / KHOA',
                key: 'requestCode',
                width: 170,
                render: (_, record) => (
                    <div className="req-col-code">
                        <div className="req-code-text">{record.requestCode}</div>
                        <div className="req-dept-text">{record.departmentName || '—'}</div>
                    </div>
                ),
            },
            {
                title: 'NGƯỜI BỆNH',
                dataIndex: 'patientName',
                key: 'patientName',
                render: (name, record) => (
                    <div>
                        <div className="req-patient-name">{name}</div>
                        <div className="req-patient-code">{record.patientCode}</div>
                    </div>
                ),
            },
            {
                title: 'NHÓM MÁU',
                key: 'bloodType',
                align: 'center',
                width: 120,
                render: (_, record) => {
                    if (!record.patientBloodType || !record.patientRh) {
                        return <StatusPill tone="danger" dot={false}>Chưa rõ</StatusPill>
                    }
                    const groupStr = formatBloodGroup(record.patientBloodType, record.patientRh)
                    return <BloodGroupTag value={groupStr} />
                },
            },
            {
                title: 'THỂ TÍCH',
                dataIndex: 'totalRequestedVolumeMl',
                key: 'volume',
                width: 150,
                render: (_vol, record) => (
                    <div>
                        <span className="req-units-text">{formatMl(record.totalRequestedVolumeMl)}</span>
                        {record.totalAllocatedVolumeMl > 0 && (
                            <div style={{ fontSize: 11, color: 'var(--c-text-muted)' }}>
                                Đã giữ: {formatMl(record.totalAllocatedVolumeMl)} ({record.totalAllocatedUnits} túi)
                            </div>
                        )}
                    </div>
                ),
            },
            {
                title: 'MỨC ĐỘ',
                dataIndex: 'urgencyLevel',
                key: 'urgency',
                width: 155,
                render: (level: UrgencyLevel, record) => (
                    <div style={{ display: 'flex', flexDirection: 'column', gap: 4, alignItems: 'flex-start' }}>
                        <UrgencyTag level={level} />
                        {record.issuanceMode && record.issuanceMode !== 'FULL_CROSSMATCH' && (
                            <StatusPill tone={getIssuanceModeMeta(record.issuanceMode).tone} dot={false}>
                                {getIssuanceModeMeta(record.issuanceMode).shortLabel}
                            </StatusPill>
                        )}
                    </div>
                ),
            },
            {
                title: 'TIẾN ĐỘ XỬ LÝ',
                key: 'progress',
                render: (_, record) => (
                    <RequestStatusStepper currentStep={record.currentStep} status={record.status} />
                ),
            },
            {
                title: '',
                key: 'actions',
                width: 40,
                align: 'center',
                render: (_, record) => (
                    <RightOutlined
                        className="req-arrow-icon"
                        onClick={(e) => {
                            e.stopPropagation()
                            setSelectedRequestId(record.requestId)
                            setIsDrawerOpen(true)
                        }}
                    />
                ),
            },
        ],
        [],
    )

    return (
        <PageContainer>
            <PageHeader
                breadcrumb={[
                    { title: 'Yêu cầu máu' },
                    { title: 'Lâm sàng' },
                ]}
                title="Yêu cầu máu lâm sàng"
                subtitle="Theo dõi tiến độ xử lý và thực hiện bàn giao máu an toàn hai chiều."
                extra={
                    <button
                        type="button"
                        className="btn-sync-his"
                        onClick={() => {
                            queryClient.invalidateQueries({ queryKey: ['clinical'] })
                            if (canViewRequests) {
                                if (activeTab === 'list') refetchRequests()
                                void refetchPendingSessions()
                            }
                            message.success('Đã làm mới dữ liệu đồng bộ với hệ thống!')
                        }}
                    >
                        <span className="sync-dot" />
                        <SyncOutlined />
                        <span>Đồng bộ HIS/LIS</span>
                    </button>
                }
                bottom={
                    <div className="clinical-tabbar">
                        <button
                            type="button"
                            className={`clinical-tab-btn ${activeTab === 'list' ? 'is-active' : ''}`}
                            onClick={() => setActiveTab('list')}
                        >
                            <span>Danh sách phiếu</span>
                        </button>
                        {canEditRequests && (
                            <button
                                type="button"
                                className={`clinical-tab-btn ${activeTab === 'create' ? 'is-active' : ''}`}
                                onClick={() => setActiveTab('create')}
                            >
                                <span>Lập phiếu yêu cầu mới</span>
                            </button>
                        )}
                        {canReceiveOrTransfuse && (
                            <button
                                type="button"
                                className="clinical-tab-btn"
                                onClick={() => navigate('/clinical/handovers')}
                            >
                                <span>Nhận bàn giao</span>
                                {pendingCount > 0 && <span className="tab-badge">{pendingCount}</span>}
                            </button>
                        )}
                        {canCreateReturns && (
                            <button
                                type="button"
                                className={`clinical-tab-btn ${activeTab === 'returns' ? 'is-active' : ''}`}
                                onClick={() => setActiveTab('returns')}
                            >
                                <span>Lập phiếu hoàn trả</span>
                            </button>
                        )}
                    </div>
                }
            />

            {/* Tab: Danh sách phiếu */}
            {activeTab === 'list' && (
                <SectionCard
                    title="Tiến độ yêu cầu máu"
                    subtitle="Cập nhật trạng thái theo thời gian thực từ kho máu"
                    extra={
                        <div className="clinical-filters">
                            <Input
                                placeholder="Tìm mã phiếu, người bệnh..."
                                prefix={<SearchOutlined style={{ color: 'var(--c-text-subtle)' }} />}
                                value={searchKeyword}
                                onChange={(e) => {
                                    setSearchKeyword(e.target.value)
                                    setPageNumber(1)
                                }}
                                allowClear
                                className="search-input"
                            />
                            <Dropdown
                                open={filterDropdownOpen}
                                onOpenChange={setFilterDropdownOpen}
                                trigger={['click']}
                                dropdownRender={() => (
                                    <div className="filter-dropdown-menu">
                                        <div className="filter-dropdown-menu__head">
                                            <span className="filter-dropdown-menu__title">Bộ lọc tìm kiếm</span>
                                            {(urgencyFilter || statusFilter) && (
                                                <Button
                                                    type="link"
                                                    danger
                                                    size="small"
                                                    style={{ padding: 0, height: 'auto', fontSize: 'var(--text-xs)' }}
                                                    onClick={() => {
                                                        setUrgencyFilter(undefined)
                                                        setStatusFilter(undefined)
                                                        setPageNumber(1)
                                                    }}
                                                >
                                                    Đặt lại
                                                </Button>
                                            )}
                                        </div>

                                        <div className="filter-item-title">Mức độ ưu tiên</div>
                                        <Select
                                            placeholder="Tất cả mức độ"
                                            value={urgencyFilter}
                                            onChange={(val) => {
                                                setUrgencyFilter(val)
                                                setPageNumber(1)
                                            }}
                                            allowClear
                                            style={{ width: '100%', marginBottom: 14 }}
                                            options={[
                                                { label: 'Cấp cứu', value: 'EMERGENCY' },
                                                { label: 'Khẩn', value: 'URGENT' },
                                                { label: 'Kế hoạch', value: 'ROUTINE' },
                                            ]}
                                        />

                                        <div className="filter-item-title">Trạng thái phiếu</div>
                                        <Select
                                            placeholder="Tất cả trạng thái"
                                            value={statusFilter}
                                            onChange={(val) => {
                                                setStatusFilter(val)
                                                setPageNumber(1)
                                            }}
                                            allowClear
                                            style={{ width: '100%' }}
                                            options={[
                                                { label: 'Bản nháp', value: 'DRAFT' },
                                                { label: 'Đã gửi (Chờ duyệt)', value: 'PENDING' },
                                                { label: 'Sẵn sàng bàn giao', value: 'READY' },
                                                { label: 'Đã hoàn thành', value: 'COMPLETED' },
                                                { label: 'Đã từ chối', value: 'REJECTED' },
                                            ]}
                                        />

                                        <div className="filter-dropdown-menu__foot">
                                            <Button
                                                size="small"
                                                onClick={() => {
                                                    setUrgencyFilter(undefined)
                                                    setStatusFilter(undefined)
                                                    setPageNumber(1)
                                                }}
                                            >
                                                Xóa lọc
                                            </Button>
                                            <Button
                                                size="small"
                                                type="primary"
                                                onClick={() => setFilterDropdownOpen(false)}
                                            >
                                                Áp dụng
                                            </Button>
                                        </div>
                                    </div>
                                )}
                            >
                                <Button icon={<FilterOutlined />}>
                                    Bộ lọc {urgencyFilter || statusFilter ? '•' : ''}
                                </Button>
                            </Dropdown>
                        </div>
                    }
                >
                    {/* Thanh hiển thị các tag lọc đang kích hoạt */}
                    {hasActiveFilter && (
                        <div className="active-filters-bar">
                            <span style={{ fontSize: 'var(--text-xs)', color: 'var(--c-text-muted)' }}>Đang lọc:</span>
                            {searchKeyword.trim() && (
                                <Tag
                                    closable
                                    onClose={() => {
                                        setSearchKeyword('')
                                        setPageNumber(1)
                                    }}
                                    color="default"
                                >
                                    Từ khóa: &quot;{searchKeyword}&quot;
                                </Tag>
                            )}
                            {urgencyFilter && (
                                <Tag
                                    closable
                                    onClose={() => {
                                        setUrgencyFilter(undefined)
                                        setPageNumber(1)
                                    }}
                                    color="orange"
                                >
                                    Mức độ: {getUrgencyMeta(urgencyFilter as any).label}
                                </Tag>
                            )}
                            {statusFilter && (
                                <Tag
                                    closable
                                    onClose={() => {
                                        setStatusFilter(undefined)
                                        setPageNumber(1)
                                    }}
                                    color="blue"
                                >
                                    Trạng thái: {getStatusMeta(statusFilter as any).label}
                                </Tag>
                            )}
                            <Button
                                type="link"
                                danger
                                size="small"
                                icon={<CloseCircleOutlined />}
                                onClick={handleResetAllFilters}
                                style={{ padding: 0, height: 'auto', fontSize: 'var(--text-xs)' }}
                            >
                                Xóa tất cả bộ lọc
                            </Button>
                        </div>
                    )}

                    <Table
                        columns={requestColumns}
                        dataSource={requestPage?.items || []}
                        rowKey="requestId"
                        loading={isRequestsLoading || isRequestsFetching}
                        pagination={{
                            current: pageNumber,
                            pageSize,
                            total: requestPage?.totalCount || 0,
                            showSizeChanger: true,
                            pageSizeOptions: ['10', '20', '50', '100'],
                            onChange: (p, ps) => {
                                setPageNumber(ps !== pageSize ? 1 : p)
                                setPageSize(ps)
                            },
                            showTotal: (total, range) => `Hiển thị ${range[0]}–${range[1]} trong ${total} phiếu yêu cầu`,
                        }}
                        onRow={(record) => ({
                            onClick: () => {
                                setSelectedRequestId(record.requestId)
                                setIsDrawerOpen(true)
                            },
                            className: 'clickable-row',
                        })}
                        className="clinical-request-table"
                    />

                    {/* Nút nổi quét nhận bàn giao góc dưới -> mở Màn hình 3 */}
                    {canReceiveOrTransfuse && (
                        <div className="floating-action-bar">
                            <Button
                                type="primary"
                                icon={<ScanOutlined />}
                                size="large"
                                onClick={() => navigate('/clinical/handovers')}
                            >
                                Quét nhận bàn giao
                            </Button>
                        </div>
                    )}
                </SectionCard>
            )}

            {/* Tab: Lập phiếu yêu cầu mới / Chỉnh sửa phiếu nháp */}
            {activeTab === 'create' && canEditRequests && (
                <SectionCard
                    title={
                        editingDraft
                            ? `Chỉnh sửa phiếu nháp (${editingDraft.requestCode})`
                            : 'Lập phiếu yêu cầu máu mới'
                    }
                >
                    {editingDraft && (
                        <Alert
                            type="info"
                            showIcon
                            style={{ marginBottom: 20 }}
                            message={`Đang chỉnh sửa bản nháp ${editingDraft.requestCode}`}
                            description="Mọi thay đổi khi bấm Lưu nháp hoặc Gửi phiếu sẽ cập nhật trực tiếp trên phiếu nháp gốc này, không tạo phiếu mới."
                            action={
                                <Button
                                    size="small"
                                    onClick={handleCancelEditDraft}
                                    disabled={isSubmittingRequest}
                                >
                                    Hủy chỉnh sửa &amp; Tạo mới
                                </Button>
                            }
                        />
                    )}

                    <Form
                        form={form}
                        layout="vertical"
                        className="create-request-form"
                        initialValues={{
                            urgencyLevel: 'URGENT',
                            issuanceMode: 'FULL_CROSSMATCH',
                            hasRecentTransfusionOrPregnancy: false,
                            items: [
                                {
                                    componentTypeId: componentTypes[0]?.componentTypeId,
                                    requestedVolumeMl: getDefaultVolumeForComponent(componentTypes[0]?.typeCode),
                                },
                            ],
                        }}
                    >
                        {/* Hàng 1: Bệnh nhân + nút Chọn hồ sơ bệnh nhân */}
                        <Form.Item
                            label={<span className="form-label-bold">Bệnh nhân <span className="req-star">*</span></span>}
                            required
                            style={{ marginBottom: 20 }}
                        >
                            <div className="patient-picker-row">
                                <Form.Item
                                    name="patientDisplay"
                                    noStyle
                                    rules={[{ required: true, message: 'Vui lòng chọn hồ sơ bệnh nhân' }]}
                                >
                                    <Input
                                        readOnly
                                        value={
                                            selectedPatient
                                                ? `${selectedPatient.fullName} - ${selectedPatient.patientCode}`
                                                : form.getFieldValue('patientDisplay') || ''
                                        }
                                        placeholder="Chưa chọn người bệnh - Bấm 'Chọn hồ sơ bệnh nhân' để tra cứu hoặc tạo mới"
                                        className="patient-display-input"
                                    />
                                </Form.Item>
                                <Button
                                    type="default"
                                    onClick={() => setIsHisModalOpen(true)}
                                    disabled={!canEditRequests || isSubmittingRequest}
                                    className="btn-choose-his"
                                >
                                    Chọn hồ sơ bệnh nhân
                                </Button>
                            </div>
                            {selectedPatient && (
                                <div className="patient-selected-hint" style={{ display: 'flex', flexWrap: 'wrap', gap: 8, alignItems: 'center' }}>
                                    <span>
                                        Đã chọn: <strong>{selectedPatient.fullName}</strong> ({selectedPatient.patientCode}
                                        {selectedPatient.gender ? ` - ${selectedPatient.gender}` : ''}
                                        {selectedPatient.age != null ? ` - ${selectedPatient.age} tuổi` : ''})
                                    </span>
                                    {selectedPatient.confirmedBloodGroupDisplay ? (
                                        <StatusPill tone="success" dot={false}>
                                            Nhóm khẳng định: {selectedPatient.confirmedBloodGroupDisplay}
                                        </StatusPill>
                                    ) : (
                                        <StatusPill tone="neutral" dot={false}>
                                            Chưa có nhóm máu khẳng định tại viện
                                        </StatusPill>
                                    )}
                                    {selectedPatient.hasIrregularAntibody && (
                                        <StatusPill tone="danger" dot={false}>
                                            Tiền sử có kháng thể bất thường
                                        </StatusPill>
                                    )}
                                </div>
                            )}
                        </Form.Item>

                        {/* Hàng 2: Mức độ ưu tiên & Nhóm máu */}
                        <div className="form-two-cols">
                            <Form.Item
                                name="urgencyLevel"
                                label={<span className="form-label-bold">Mức độ ưu tiên <span className="req-star">*</span></span>}
                                rules={[{ required: true, message: 'Vui lòng chọn mức độ ưu tiên' }]}
                            >
                                <Select
                                    onChange={handleUrgencyChange}
                                    options={[
                                        { label: 'Cấp cứu (Khẩn cấp nguy hiểm tính mạng)', value: 'EMERGENCY' },
                                        { label: 'Khẩn (Cần cấp trong vòng 1-2 giờ)', value: 'URGENT' },
                                        { label: 'Kế hoạch (Phẫu thuật / điều trị thường quy)', value: 'ROUTINE' },
                                    ]}
                                    size="large"
                                />
                            </Form.Item>

                            <Form.Item
                                name="bloodGroup"
                                label={
                                    <span className="form-label-bold">
                                        Nhóm máu người bệnh{' '}
                                        {watchedUrgency === 'EMERGENCY' ? (
                                            <span style={{ fontWeight: 400, color: 'var(--c-text-muted)' }}>
                                                (có thể để trống nếu chưa kịp định nhóm)
                                            </span>
                                        ) : (
                                            <span className="req-star">*</span>
                                        )}
                                    </span>
                                }
                                rules={[
                                    {
                                        required: watchedUrgency !== 'EMERGENCY',
                                        message: 'Vui lòng chọn nhóm máu người bệnh',
                                    },
                                ]}
                            >
                                <Select
                                    allowClear={watchedUrgency === 'EMERGENCY'}
                                    onChange={handleBloodGroupChange}
                                    placeholder={
                                        watchedUrgency === 'EMERGENCY'
                                            ? 'Để trống nếu chưa rõ nhóm máu (cấp cứu O- / AB)'
                                            : 'Chọn nhóm máu (ABO/Rh)'
                                    }
                                    options={BLOOD_GROUPS_DISPLAY.map((g) => ({ label: g, value: g }))}
                                    size="large"
                                />
                            </Form.Item>
                        </div>

                        {/* Hàng 2b: Chế độ cấp phát & Tiền sử 3 tháng */}
                        <div className="form-two-cols">
                            <Form.Item
                                name="issuanceMode"
                                label={<span className="form-label-bold">Chế độ hòa hợp &amp; cấp phát <span className="req-star">*</span></span>}
                                rules={[{ required: true, message: 'Vui lòng chọn chế độ cấp phát' }]}
                            >
                                <Select
                                    size="large"
                                    onChange={handleIssuanceModeChange}
                                    options={[
                                        {
                                            label: 'Hòa hợp đầy đủ (3 môi trường)',
                                            value: 'FULL_CROSSMATCH',
                                            disabled: watchedUrgency === 'EMERGENCY' && !watchedBloodGroup,
                                        },
                                        {
                                            label: 'Khẩn cấp (cấp sau pha 22°C, chờ 37°C / AHG)',
                                            value: 'URGENT_PENDING_AHG',
                                            disabled:
                                                watchedUrgency === 'ROUTINE' ||
                                                (watchedUrgency === 'EMERGENCY' && !watchedBloodGroup),
                                        },
                                        {
                                            label: 'Tối khẩn (cấp ngay - chưa hòa hợp)',
                                            value: 'EMERGENCY_BYPASS',
                                            disabled: watchedUrgency !== 'EMERGENCY',
                                        },
                                    ]}
                                />
                            </Form.Item>

                            <Form.Item
                                name="hasRecentTransfusionOrPregnancy"
                                valuePropName="checked"
                                label={<span className="form-label-bold">Tiền sử miễn dịch gần đây</span>}
                            >
                                <Checkbox>
                                    Có truyền máu hoặc mang thai trong vòng 3 tháng gần đây (mẫu máu hiệu lực 72 giờ)
                                </Checkbox>
                            </Form.Item>
                        </div>

                        {watchedIssuanceMode === 'EMERGENCY_BYPASS' && (
                            <Alert
                                type="error"
                                showIcon
                                style={{ marginBottom: 16 }}
                                title="Chế độ cấp máu tối khẩn chưa hòa hợp"
                                description={
                                    <div style={{ display: 'grid', gap: 10, marginTop: 6 }}>
                                        <span>
                                            Đơn vị máu sẽ được gắn nhãn cảnh báo <strong>CHƯA HÒA HỢP</strong> và hệ thống sẽ đưa vào danh sách truy đuổi xét nghiệm hòa hợp hồi cứu. Nếu chưa rõ nhóm máu, kho máu ưu tiên cấp hồng cầu nhóm O Rh(-) (hoặc O Rh(+) với nam / nữ từ 50 tuổi trở lên) và huyết tương/tiểu cầu nhóm AB.
                                        </span>
                                        <Form.Item
                                            name="physicianEmergencyApproval"
                                            label="Bác sĩ xác nhận chịu trách nhiệm cấp tối khẩn"
                                            rules={[
                                                {
                                                    required: true,
                                                    whitespace: true,
                                                    message: 'Vui lòng nhập họ tên bác sĩ xác nhận cấp tối khẩn.',
                                                },
                                                { min: 3, message: 'Tối thiểu 3 ký tự.' },
                                            ]}
                                            style={{ marginBottom: 0 }}
                                        >
                                            <Input
                                                maxLength={200}
                                                placeholder="Họ tên bác sĩ trực / bác sĩ điều trị ký cam kết cấp tối khẩn"
                                            />
                                        </Form.Item>
                                    </div>
                                }
                            />
                        )}

                        {/* Hàng 3: Danh sách chế phẩm máu & thể tích (ml) */}
                        <Form.Item
                            label={<span className="form-label-bold">Danh sách chế phẩm máu &amp; Thể tích yêu cầu (ml) <span className="req-star">*</span></span>}
                            required
                            style={{ marginBottom: 20 }}
                        >
                            <Form.List name="items">
                                {(fields, { add, remove }) => {
                                    const currentItems = watchedFormItems ?? []
                                    return (
                                        <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
                                            {fields.map(({ key, name, ...restField }) => {
                                                const currentId = currentItems[name]?.componentTypeId
                                                const currentVolume = currentItems[name]?.requestedVolumeMl
                                                const currentComp = componentTypes.find(
                                                    (c) => c.componentTypeId === currentId,
                                                )
                                                const presets = getPresetsForComponent(currentComp?.typeCode)
                                                const usedIds = new Set(
                                                    currentItems
                                                        .map((it, idx) => (idx === name ? undefined : it?.componentTypeId))
                                                        .filter(Boolean),
                                                )
                                                return (
                                                    <div
                                                        key={key}
                                                        style={{
                                                            display: 'flex',
                                                            flexDirection: 'column',
                                                            gap: 6,
                                                            padding: 12,
                                                            borderRadius: 10,
                                                            border: '1px solid var(--c-border)',
                                                            background: 'var(--c-surface-muted)',
                                                        }}
                                                    >
                                                        <div
                                                            style={{
                                                                display: 'grid',
                                                                gridTemplateColumns: 'minmax(0, 1fr) 170px auto',
                                                                gap: 10,
                                                                alignItems: 'start',
                                                            }}
                                                        >
                                                            <Form.Item
                                                                {...restField}
                                                                name={[name, 'componentTypeId']}
                                                                rules={[{ required: true, message: 'Chọn loại chế phẩm' }]}
                                                                style={{ marginBottom: 0 }}
                                                            >
                                                                <Select
                                                                    placeholder="Chọn loại chế phẩm máu"
                                                                    size="large"
                                                                    onChange={(nextCompId) => {
                                                                        const comp = componentTypes.find(
                                                                            (c) => c.componentTypeId === nextCompId,
                                                                        )
                                                                        if (comp) {
                                                                            form.setFieldValue(
                                                                                ['items', name, 'requestedVolumeMl'],
                                                                                getDefaultVolumeForComponent(comp.typeCode),
                                                                            )
                                                                        }
                                                                    }}
                                                                    options={componentTypes.map((c) => ({
                                                                        label: `${c.typeName} (${c.typeCode})`,
                                                                        value: c.componentTypeId,
                                                                        disabled:
                                                                            usedIds.has(c.componentTypeId) &&
                                                                            c.componentTypeId !== currentId,
                                                                    }))}
                                                                />
                                                            </Form.Item>

                                                            <Form.Item
                                                                {...restField}
                                                                name={[name, 'requestedVolumeMl']}
                                                                rules={[
                                                                    { required: true, message: 'Nhập thể tích (ml)' },
                                                                    {
                                                                        type: 'number',
                                                                        min: MIN_REQUESTED_VOLUME_ML,
                                                                        max: MAX_REQUESTED_VOLUME_ML,
                                                                        message: `Từ ${MIN_REQUESTED_VOLUME_ML}–${MAX_REQUESTED_VOLUME_ML} ml`,
                                                                    },
                                                                ]}
                                                                style={{ marginBottom: 0 }}
                                                            >
                                                                <InputNumber
                                                                    min={MIN_REQUESTED_VOLUME_ML}
                                                                    max={MAX_REQUESTED_VOLUME_ML}
                                                                    step={50}
                                                                    addonAfter="ml"
                                                                    style={{ width: '100%' }}
                                                                    size="large"
                                                                    placeholder="Thể tích"
                                                                />
                                                            </Form.Item>

                                                            <Button
                                                                size="large"
                                                                type="text"
                                                                danger
                                                                icon={<DeleteOutlined />}
                                                                disabled={fields.length <= 1 || isSubmittingRequest}
                                                                onClick={() => remove(name)}
                                                                aria-label="Xóa dòng chế phẩm"
                                                            />
                                                        </div>

                                                        <div
                                                            style={{
                                                                display: 'flex',
                                                                alignItems: 'center',
                                                                gap: 6,
                                                                flexWrap: 'wrap',
                                                            }}
                                                        >
                                                            <span
                                                                style={{
                                                                    fontSize: 'var(--text-xs)',
                                                                    color: 'var(--c-text-muted)',
                                                                }}
                                                            >
                                                                Chọn nhanh:
                                                            </span>
                                                            {presets.map((ml) => (
                                                                <Button
                                                                    key={ml}
                                                                    size="small"
                                                                    type={currentVolume === ml ? 'primary' : 'default'}
                                                                    ghost={currentVolume === ml}
                                                                    onClick={() =>
                                                                        form.setFieldValue(
                                                                            ['items', name, 'requestedVolumeMl'],
                                                                            ml,
                                                                        )
                                                                    }
                                                                >
                                                                    {ml} ml
                                                                </Button>
                                                            ))}
                                                            {typeof currentVolume === 'number' &&
                                                                currentVolume > 0 &&
                                                                currentVolume <= PEDIATRIC_REQUEST_THRESHOLD_ML && (
                                                                    <Tag color="blue" style={{ marginLeft: 4 }}>
                                                                        Thể tích nhỏ (≤ {PEDIATRIC_REQUEST_THRESHOLD_ML} ml - ưu tiên túi nhi khoa)
                                                                    </Tag>
                                                                )}
                                                        </div>
                                                    </div>
                                                )
                                            })}

                                            <div>
                                                <Button
                                                    type="dashed"
                                                    icon={<PlusOutlined />}
                                                    disabled={
                                                        fields.length >= componentTypes.length || isSubmittingRequest
                                                    }
                                                    onClick={() => {
                                                        const used = new Set(
                                                            currentItems.map((it) => it?.componentTypeId).filter(Boolean),
                                                        )
                                                        const nextComp = componentTypes.find(
                                                            (c) => !used.has(c.componentTypeId),
                                                        )
                                                        add({
                                                            componentTypeId: nextComp?.componentTypeId,
                                                            requestedVolumeMl: getDefaultVolumeForComponent(
                                                                nextComp?.typeCode,
                                                            ),
                                                        })
                                                    }}
                                                >
                                                    Thêm chế phẩm khác
                                                </Button>
                                            </div>
                                        </div>
                                    )
                                }}
                            </Form.List>
                        </Form.Item>

                        {/* Hàng 4: Chỉ định lâm sàng */}
                        <Form.Item
                            name="diagnosis"
                            label={<span className="form-label-bold">Chỉ định lâm sàng</span>}
                        >
                            <Input.TextArea
                                rows={4}
                                maxLength={255}
                                showCount
                                placeholder="Mô tả chỉ định truyền máu và tình trạng lâm sàng của người bệnh..."
                            />
                        </Form.Item>

                        {/* Nút hành động */}
                        <div className="form-actions-row">
                            <Button
                                size="large"
                                onClick={handleSaveDraft}
                                loading={isSubmittingRequest}
                                disabled={!canEditRequests || isSubmittingRequest}
                            >
                                {editingDraft ? 'Lưu thay đổi nháp' : 'Lưu nháp'}
                            </Button>
                            <Button
                                type="primary"
                                size="large"
                                onClick={handleReviewAndSend}
                                loading={isSubmittingRequest}
                                disabled={!canEditRequests || isSubmittingRequest}
                            >
                                Xem lại &amp; Gửi phiếu
                            </Button>
                        </div>
                    </Form>
                </SectionCard>
            )}

            {/* Tab: Lập phiếu hoàn trả (Màn hình 5) */}
            {activeTab === 'returns' && canCreateReturns && <ClinicalReturnCreatePanel />}

            {/* Modal Chọn hoặc tạo hồ sơ bệnh nhân */}
            <SelectPatientHisModal
                open={isHisModalOpen}
                onClose={() => setIsHisModalOpen(false)}
                onSelectPatient={handleSelectPatient}
                currentSelectedCode={selectedPatient?.patientCode}
            />

            {/* Modal Xác nhận gửi phiếu */}
            <ConfirmSendRequestModal
                open={isConfirmModalOpen}
                loading={isSubmittingRequest}
                data={confirmData}
                onClose={() => {
                    if (isSubmittingRequest) return
                    setIsConfirmModalOpen(false)
                    setConfirmContext(null)
                    setConfirmData(null)
                }}
                onConfirm={handleConfirmSubmit}
            />

            {/* Drawer xem chi tiết phiếu */}
            <BloodRequestDetailDrawer
                requestId={selectedRequestId}
                open={isDrawerOpen}
                onClose={() => {
                    setIsDrawerOpen(false)
                    setSelectedRequestId(null)
                }}
                onEditDraft={handleEditDraft}
                onSubmitDraft={handleSubmitDraft}
            />
        </PageContainer>
    )
}
