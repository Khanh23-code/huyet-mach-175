using HuyetMach175.Modules.Clinical.DTOs.Common;
using HuyetMach175.Modules.Clinical.DTOs.Patients;

namespace HuyetMach175.Modules.Clinical.Services;

public interface IPatientsService
{
    Task<PagedResult<PatientDto>> GetPatientsAsync(PatientFilterDto filter);
    Task<PatientDto> GetPatientByIdAsync(Guid patientId);
    Task<PatientDto> CreatePatientAsync(CreatePatientRequest request, Guid userId, string? ipAddress);
    Task<PatientDto> UpdatePatientAsync(Guid patientId, UpdatePatientRequest request, Guid userId, string? ipAddress);
}
