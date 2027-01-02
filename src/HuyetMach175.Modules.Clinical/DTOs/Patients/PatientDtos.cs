using System.ComponentModel.DataAnnotations;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Modules.Clinical.DTOs.Patients;

public class PatientDto
{
    public Guid PatientId { get; set; }
    public string PatientCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public DateOnly? DateOfBirth { get; set; }
    public int? Age { get; set; }
    public string? Gender { get; set; }
    public BloodType? ConfirmedBloodType { get; set; }
    public RhFactor? ConfirmedRh { get; set; }
    public string? ConfirmedBloodGroupDisplay { get; set; }
    public bool HasIrregularAntibody { get; set; }
    public string? HistoryNotes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class PatientFilterDto
{
    public string? Search { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public class CreatePatientRequest
{
    [Required(ErrorMessage = "Mã hồ sơ bệnh nhân (patientCode) là bắt buộc.")]
    [MaxLength(50, ErrorMessage = "Mã hồ sơ bệnh nhân không được vượt quá 50 ký tự.")]
    public string PatientCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Họ tên bệnh nhân (fullName) là bắt buộc.")]
    [MaxLength(100, ErrorMessage = "Họ tên bệnh nhân không được vượt quá 100 ký tự.")]
    public string FullName { get; set; } = string.Empty;

    public DateOnly? DateOfBirth { get; set; }

    [MaxLength(10, ErrorMessage = "Giới tính không được vượt quá 10 ký tự.")]
    public string? Gender { get; set; }

    public bool HasIrregularAntibody { get; set; }

    [MaxLength(500, ErrorMessage = "Ghi chú tiền sử không được vượt quá 500 ký tự.")]
    public string? HistoryNotes { get; set; }
}

public class UpdatePatientRequest
{
    [Required(ErrorMessage = "Họ tên bệnh nhân (fullName) là bắt buộc.")]
    [MaxLength(100, ErrorMessage = "Họ tên bệnh nhân không được vượt quá 100 ký tự.")]
    public string FullName { get; set; } = string.Empty;

    public DateOnly? DateOfBirth { get; set; }

    [MaxLength(10, ErrorMessage = "Giới tính không được vượt quá 10 ký tự.")]
    public string? Gender { get; set; }

    public bool HasIrregularAntibody { get; set; }

    [MaxLength(500, ErrorMessage = "Ghi chú tiền sử không được vượt quá 500 ký tự.")]
    public string? HistoryNotes { get; set; }
}
