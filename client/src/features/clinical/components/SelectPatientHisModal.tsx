import { useEffect, useState } from 'react'
import { Alert, Button, Checkbox, DatePicker, Form, Input, Modal, Radio, Segmented, Spin } from 'antd'
import { CloseOutlined, PlusOutlined, SearchOutlined, WarningOutlined } from '@ant-design/icons'
import dayjs, { type Dayjs } from 'dayjs'
import { BloodGroupTag, StatusPill } from '@/shared/components'
import { getInitials } from '@/shared/utils/string'
import { useCreatePatient, usePatients } from '../hooks'
import type { PatientDto } from '../types'
import './SelectPatientHisModal.css'

interface SelectPatientHisModalProps {
    open: boolean
    onClose: () => void
    onSelectPatient: (patient: PatientDto) => void
    currentSelectedCode?: string
}

interface CreatePatientFormValues {
    patientCode: string
    fullName: string
    dateOfBirth?: Dayjs | null
    gender?: string
    hasIrregularAntibody?: boolean
    historyNotes?: string
}

export const SelectPatientHisModal: React.FC<SelectPatientHisModalProps> = ({
    open,
    onClose,
    onSelectPatient,
    currentSelectedCode,
}) => {
    const [mode, setMode] = useState<'search' | 'create'>('search')
    const [searchKeyword, setSearchKeyword] = useState('')
    const [appliedKeyword, setAppliedKeyword] = useState('')
    const [selectedPatient, setSelectedPatient] = useState<PatientDto | null>(null)
    const [createForm] = Form.useForm<CreatePatientFormValues>()

    const { data, isLoading, isFetching } = usePatients(
        { search: appliedKeyword.trim() || undefined, pageNumber: 1, pageSize: 30 },
        { enabled: open && mode === 'search' },
    )
    const createPatientMutation = useCreatePatient()

    const patientList = data?.items ?? []

    useEffect(() => {
        if (open) {
            setMode('search')
            setSelectedPatient(null)
            createForm.resetFields()
        }
    }, [open, createForm])

    const handleSearch = () => {
        setAppliedKeyword(searchKeyword)
    }

    const handleConfirmSelect = () => {
        const patientToConfirm =
            selectedPatient || patientList.find((p) => p.patientCode === currentSelectedCode)
        if (patientToConfirm) {
            onSelectPatient(patientToConfirm)
            onClose()
        }
    }

    const handleCreatePatient = async () => {
        try {
            const values = await createForm.validateFields()
            const created = await createPatientMutation.mutateAsync({
                patientCode: values.patientCode.trim().toUpperCase(),
                fullName: values.fullName.trim(),
                dateOfBirth: values.dateOfBirth ? values.dateOfBirth.format('YYYY-MM-DD') : null,
                gender: values.gender || null,
                hasIrregularAntibody: Boolean(values.hasIrregularAntibody),
                historyNotes: values.historyNotes?.trim() || null,
            })
            onSelectPatient(created)
            onClose()
        } catch {
            // Validation or API error already shown
        }
    }

    return (
        <Modal
            open={open}
            onCancel={onClose}
            footer={null}
            closeIcon={<CloseOutlined className="his-modal__close-icon" />}
            width={680}
            className="his-patient-modal"
            style={{ top: 24, paddingBottom: 24 }}
            destroyOnHidden
        >
            <div className="his-modal__header">
                <div className="his-modal__badge">
                    <StatusPill tone="primary" dot={false}>Hồ sơ bệnh nhân</StatusPill>
                </div>
                <h2 className="his-modal__title">Chọn hoặc tạo hồ sơ bệnh nhân</h2>
                <p className="his-modal__subtitle">
                    Tra cứu bệnh nhân đã lưu kèm lịch sử nhóm máu khẳng định và kháng thể bất thường, hoặc tạo nhanh hồ sơ mới cho ca tiếp nhận.
                </p>
            </div>

            <div style={{ marginBottom: 16 }}>
                <Segmented
                    block
                    value={mode}
                    onChange={(val) => setMode(val as 'search' | 'create')}
                    options={[
                        { label: 'Tra cứu hồ sơ bệnh nhân', value: 'search', icon: <SearchOutlined /> },
                        { label: 'Tạo hồ sơ bệnh nhân mới', value: 'create', icon: <PlusOutlined /> },
                    ]}
                />
            </div>

            {mode === 'search' ? (
                <>
                    <div className="his-modal__search-box">
                        <Input
                            placeholder="Tìm theo mã hồ sơ bệnh nhân hoặc họ tên..."
                            value={searchKeyword}
                            onChange={(e) => setSearchKeyword(e.target.value)}
                            onPressEnter={handleSearch}
                            allowClear
                            onClear={() => setAppliedKeyword('')}
                            className="his-modal__input"
                        />
                        <Button type="default" onClick={handleSearch} loading={isFetching} className="his-modal__search-btn">
                            Tìm
                        </Button>
                    </div>

                    <div className="his-modal__list">
                        {isLoading ? (
                            <div className="his-modal__empty">
                                <Spin />
                                <p style={{ marginTop: 8 }}>Đang tải danh sách hồ sơ bệnh nhân...</p>
                            </div>
                        ) : patientList.length === 0 ? (
                            <div className="his-modal__empty">
                                <SearchOutlined style={{ fontSize: 28, color: 'var(--c-text-subtle)', marginBottom: 8 }} />
                                <p>
                                    {appliedKeyword
                                        ? `Không tìm thấy bệnh nhân phù hợp với từ khóa "${appliedKeyword}"`
                                        : 'Chưa có hồ sơ bệnh nhân nào trong hệ thống.'}
                                </p>
                                <Button
                                    type="primary"
                                    size="small"
                                    icon={<PlusOutlined />}
                                    style={{ marginTop: 8 }}
                                    onClick={() => setMode('create')}
                                >
                                    Tạo hồ sơ bệnh nhân mới
                                </Button>
                            </div>
                        ) : (
                            patientList.map((p) => {
                                const isSelected =
                                    selectedPatient?.patientId === p.patientId ||
                                    (!selectedPatient && currentSelectedCode === p.patientCode)

                                return (
                                    <div
                                        key={p.patientId}
                                        className={`his-patient-card ${isSelected ? 'is-selected' : ''}`}
                                        onClick={() => setSelectedPatient(p)}
                                    >
                                        <div className="his-patient-card__avatar">
                                            {getInitials(p.fullName)}
                                        </div>
                                        <div className="his-patient-card__info">
                                            <div className="his-patient-card__name-line">
                                                <span className="his-patient-card__name">{p.fullName}</span>
                                                {p.gender && (
                                                    <>
                                                        <span className="his-patient-card__dot">-</span>
                                                        <span className="his-patient-card__age">{p.gender}</span>
                                                    </>
                                                )}
                                                {p.age != null && (
                                                    <>
                                                        <span className="his-patient-card__dot">-</span>
                                                        <span className="his-patient-card__age">{p.age} tuổi</span>
                                                    </>
                                                )}
                                            </div>
                                            <div
                                                className="his-patient-card__location-line"
                                                style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}
                                            >
                                                <span className="text-mono">{p.patientCode}</span>
                                                {p.confirmedBloodGroupDisplay ? (
                                                    <BloodGroupTag value={p.confirmedBloodGroupDisplay} size="sm" />
                                                ) : (
                                                    <StatusPill tone="neutral" dot={false}>
                                                        Chưa định nhóm khẳng định
                                                    </StatusPill>
                                                )}
                                                {p.hasIrregularAntibody && (
                                                    <StatusPill tone="danger" dot={false}>
                                                        <WarningOutlined /> Có kháng thể bất thường
                                                    </StatusPill>
                                                )}
                                            </div>
                                            {p.historyNotes && (
                                                <div className="his-patient-card__diagnosis">
                                                    {p.historyNotes}
                                                </div>
                                            )}
                                        </div>
                                    </div>
                                )
                            })
                        )}
                    </div>

                    <div className="his-modal__footer">
                        <Button size="large" onClick={onClose}>
                            Hủy
                        </Button>
                        <Button
                            type="primary"
                            size="large"
                            disabled={!selectedPatient && !patientList.some((p) => p.patientCode === currentSelectedCode)}
                            onClick={handleConfirmSelect}
                        >
                            Chọn bệnh nhân
                        </Button>
                    </div>
                </>
            ) : (
                <>
                    <Alert
                        type="info"
                        showIcon
                        style={{ marginBottom: 16 }}
                        title="Nhóm máu khẳng định được phòng xét nghiệm cập nhật"
                        description="Khi tạo mới hồ sơ hành chính, nhóm máu khẳng định sẽ để trống cho tới khi phòng xét nghiệm định nhóm 2 phương pháp. Với ca tối khẩn chưa rõ nhóm máu, bác sĩ có thể lập phiếu cấp cứu ngay sau khi tạo hồ sơ."
                    />
                    <Form<CreatePatientFormValues> form={createForm} layout="vertical" requiredMark="optional">
                        <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 12 }}>
                            <Form.Item
                                name="patientCode"
                                label="Mã hồ sơ bệnh nhân (PID)"
                                rules={[
                                    { required: true, whitespace: true, message: 'Vui lòng nhập mã hồ sơ bệnh nhân.' },
                                    { max: 50, message: 'Tối đa 50 ký tự.' },
                                ]}
                            >
                                <Input maxLength={50} placeholder="VD: BN-270102-1001" />
                            </Form.Item>
                            <Form.Item
                                name="fullName"
                                label="Họ và tên bệnh nhân"
                                rules={[
                                    { required: true, whitespace: true, message: 'Vui lòng nhập họ tên bệnh nhân.' },
                                    { max: 100, message: 'Tối đa 100 ký tự.' },
                                ]}
                            >
                                <Input maxLength={100} placeholder="Nhập họ và tên đầy đủ" />
                            </Form.Item>
                        </div>

                        <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 12 }}>
                            <Form.Item name="dateOfBirth" label="Ngày sinh">
                                <DatePicker
                                    format="DD/MM/YYYY"
                                    style={{ width: '100%' }}
                                    placeholder="Chọn ngày sinh"
                                    disabledDate={(current) => Boolean(current && current.isAfter(dayjs(), 'day'))}
                                />
                            </Form.Item>
                            <Form.Item name="gender" label="Giới tính">
                                <Radio.Group
                                    optionType="button"
                                    buttonStyle="solid"
                                    options={[
                                        { label: 'Nam', value: 'Nam' },
                                        { label: 'Nữ', value: 'Nữ' },
                                        { label: 'Khác', value: 'Khác' },
                                    ]}
                                />
                            </Form.Item>
                        </div>

                        <Form.Item name="hasIrregularAntibody" valuePropName="checked">
                            <Checkbox>Ghi nhận tiền sử có kháng thể bất thường</Checkbox>
                        </Form.Item>

                        <Form.Item
                            name="historyNotes"
                            label="Ghi chú tiền sử truyền máu / lâm sàng (nếu có)"
                            rules={[{ max: 500, message: 'Tối đa 500 ký tự.' }]}
                        >
                            <Input.TextArea
                                rows={3}
                                maxLength={500}
                                showCount
                                placeholder="VD: Tiền sử truyền máu nhiều lần, phản ứng truyền máu trước đó, tình trạng cấp cứu..."
                            />
                        </Form.Item>
                    </Form>

                    <div className="his-modal__footer">
                        <Button size="large" onClick={() => setMode('search')} disabled={createPatientMutation.isPending}>
                            Quay lại danh sách
                        </Button>
                        <Button
                            type="primary"
                            size="large"
                            loading={createPatientMutation.isPending}
                            onClick={handleCreatePatient}
                        >
                            Tạo &amp; Chọn bệnh nhân
                        </Button>
                    </div>
                </>
            )}
        </Modal>
    )
}
