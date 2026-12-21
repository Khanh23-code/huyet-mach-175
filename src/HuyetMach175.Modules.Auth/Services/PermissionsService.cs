using HuyetMach175.Api.Data;
using HuyetMach175.Modules.Auth.DTOs.Permissions;
using HuyetMach175.Modules.Auth.Mappings;
using Microsoft.EntityFrameworkCore;

namespace HuyetMach175.Modules.Auth.Services;

public class PermissionsService : IPermissionsService
{
    private readonly ApplicationDbContext _context;

    public PermissionsService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<PermissionDto>> GetAllPermissionsAsync()
    {
        var permissions = await _context.Permissions
            .AsNoTracking()
            .OrderBy(p => p.ModuleCode)
            .ThenBy(p => p.PermissionId)
            .Select(PermissionMappings.ProjectToDto)
            .ToListAsync();

        return permissions;
    }
}
