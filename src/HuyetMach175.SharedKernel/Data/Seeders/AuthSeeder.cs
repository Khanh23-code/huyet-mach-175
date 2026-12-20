using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.SharedKernel.Services;
using Microsoft.EntityFrameworkCore;

namespace HuyetMach175.Api.Data.Seeders;

public static class AuthSeeder
{
    public static async Task SeedAuthDataAsync(ApplicationDbContext context, IPasswordHasher passwordHasher)
    {
        var defaultDepartments = new[]
        {
            new { DepartmentCode = "DEP_ADMIN", DepartmentName = "Trung tâm Công nghệ Thông tin" },
            new { DepartmentCode = "DEP_BBNK", DepartmentName = "Khoa Huyết học" },
            new { DepartmentCode = "DEP_DON", DepartmentName = "Trung tâm truyền máu" },
            new { DepartmentCode = "DEP_CLIN", DepartmentName = "Khoa Cấp cứu" },
            new { DepartmentCode = "DEP_MGT", DepartmentName = "Phòng Kế hoạch" }
        };

        foreach (var deptInfo in defaultDepartments)
        {
            var existingDept = await context.Departments
                .FirstOrDefaultAsync(d => d.DepartmentCode == deptInfo.DepartmentCode);

            if (existingDept == null)
            {
                context.Departments.Add(new Department
                {
                    DepartmentCode = deptInfo.DepartmentCode,
                    DepartmentName = deptInfo.DepartmentName,
                    CreatedAt = DateTime.UtcNow
                });
            }
            else if (existingDept.DepartmentName != deptInfo.DepartmentName)
            {
                existingDept.DepartmentName = deptInfo.DepartmentName;
            }
        }
        await context.SaveChangesAsync();

        var deptDict = await context.Departments
            .ToDictionaryAsync(d => d.DepartmentCode, d => d.DepartmentId);

        var defaultRoles = new List<Role>
        {
            new()
            {
                RoleCode = "SYS",
                RoleName = "Quản trị hệ thống",
                Description = "Quyền cao nhất toàn bộ hệ thống",
                IsActive = true
            },
            new()
            {
                RoleCode = "MGT",
                RoleName = "Ban Giám đốc / Quản lý",
                Description = "Xem báo cáo, phê duyệt chiến dịch và biên bản tiêu hủy",
                IsActive = true
            },
            new()
            {
                RoleCode = "CLIN_DOCTOR",
                RoleName = "Bác sĩ Lâm sàng",
                Description = "Lập, gửi, hủy y lệnh yêu cầu máu và theo dõi trạng thái cấp phát",
                IsActive = true
            },
            new()
            {
                RoleCode = "CLIN_NURSE",
                RoleName = "Điều dưỡng Lâm sàng",
                Description = "Nhận bàn giao túi máu, xác nhận truyền máu tại giường và lập phiếu hoàn trả",
                IsActive = true
            },
            new()
            {
                RoleCode = "SCREENING_DOCTOR",
                RoleName = "Bác sĩ Khám sàng lọc",
                Description = "Xem tờ khai, khám sàng lọc lâm sàng và kết luận đạt/không đạt hiến máu",
                IsActive = true
            },
            new()
            {
                RoleCode = "PHLEBOTOMIST",
                RoleName = "KTV Tiếp nhận & Lấy máu",
                Description = "Tiếp nhận tình nguyện viên, nhập sinh hiệu/test nhanh và thực hiện phiên lấy máu",
                IsActive = true
            },
            new()
            {
                RoleCode = "INVENTORY_TECH",
                RoleName = "KTV Kho & Điều phối máu",
                Description = "Tiếp nhận túi máu, quản lý kho tủ lạnh, điều phối xuất lô, kiểm định hoàn trả và đề xuất tiêu hủy",
                IsActive = true
            },
            new()
            {
                RoleCode = "LAB_TECH",
                RoleName = "KTV Xét nghiệm",
                Description = "Thực hiện và ghi nhận kết quả xét nghiệm sàng lọc vi sinh (TTI) và định nhóm máu",
                IsActive = true
            },
            new()
            {
                RoleCode = "PROCESSING_TECH",
                RoleName = "KTV Điều chế chế phẩm",
                Description = "Thực hiện phân tách máu toàn phần thành các chế phẩm máu",
                IsActive = true
            },
            new()
            {
                RoleCode = "BB_HEAD",
                RoleName = "Trưởng khoa / KTV trưởng NHM",
                Description = "Duyệt kết quả xét nghiệm, duyệt giải phóng kho, duyệt biên bản hủy và cấu hình chế phẩm y khoa",
                IsActive = true
            },
            new()
            {
                RoleCode = "CLIN",
                RoleName = "Bác sĩ / Nhân viên Lâm sàng (Cũ)",
                Description = "Vai trò cũ đã tách thành CLIN_DOCTOR và CLIN_NURSE theo chuẩn TT 26",
                IsActive = false
            },
            new()
            {
                RoleCode = "BBNK",
                RoleName = "Nhân viên Ngân hàng máu (Cũ)",
                Description = "Vai trò cũ đã tách thành INVENTORY_TECH, LAB_TECH, PROCESSING_TECH và BB_HEAD theo chuẩn TT 26",
                IsActive = false
            },
            new()
            {
                RoleCode = "DON",
                RoleName = "Nhân viên Tiếp nhận & Lấy máu (Cũ)",
                Description = "Vai trò cũ đã tách thành SCREENING_DOCTOR và PHLEBOTOMIST theo chuẩn TT 26",
                IsActive = false
            },
            new()
            {
                RoleCode = "NURSE",
                RoleName = "Điều dưỡng & Y tá (Cũ)",
                Description = "Vai trò mẫu đang tạm ngưng để kiểm thử bộ lọc trạng thái vai trò",
                IsActive = false
            }
        };

        var legacyDeactivatedRoleCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CLIN", "BBNK", "DON"
        };

        foreach (var role in defaultRoles)
        {
            var existingRole = await context.Roles.FirstOrDefaultAsync(r => r.RoleCode == role.RoleCode);
            if (existingRole == null)
            {
                context.Roles.Add(role);
            }
            else
            {
                existingRole.RoleName = role.RoleName;
                existingRole.Description = role.Description;
            }
        }
        await context.SaveChangesAsync();

        var defaultPermissions = new List<Permission>
        {
            new() { PermissionCode = "CAMPAIGN_VIEW", PermissionName = "Xem Đợt hiến máu", ModuleCode = "CAMPAIGN", ModuleName = "Đợt hiến máu", ActionType = PermissionAction.VIEW, Description = "Quản lý Đợt hiến máu" },
            new() { PermissionCode = "CAMPAIGN_EDIT", PermissionName = "Tạo đơn Đề xuất & Sửa Đợt hiến máu", ModuleCode = "CAMPAIGN", ModuleName = "Đợt hiến máu", ActionType = PermissionAction.EDIT, Description = "Quản lý Đợt hiến máu" },
            new() { PermissionCode = "CAMPAIGN_APPROVE", PermissionName = "Duyệt đơn Đề xuất Đợt hiến máu", ModuleCode = "CAMPAIGN", ModuleName = "Đợt hiến máu", ActionType = PermissionAction.APPROVE, Description = "Quản lý Đợt hiến máu" },
            new() { PermissionCode = "CAMPAIGN_CANCEL", PermissionName = "Từ chối đơn Đề xuất Đợt hiến máu", ModuleCode = "CAMPAIGN", ModuleName = "Đợt hiến máu", ActionType = PermissionAction.CANCEL, Description = "Quản lý Đợt hiến máu" },

            new() { PermissionCode = "DONORS_VIEW", PermissionName = "Xem thông tin Người hiến máu", ModuleCode = "DONORS", ModuleName = "Người hiến máu", ActionType = PermissionAction.VIEW, Description = "Quản lý thông tin người hiến máu" },
            new() { PermissionCode = "DONORS_EDIT", PermissionName = "Tạo mới / Sửa thông tin Người hiến máu", ModuleCode = "DONORS", ModuleName = "Người hiến máu", ActionType = PermissionAction.EDIT, Description = "Quản lý thông tin người hiến máu" },

            new() { PermissionCode = "APPOINTMENTS_VIEW", PermissionName = "Xem danh sách Lịch hẹn", ModuleCode = "APPOINTMENTS", ModuleName = "Lịch hẹn", ActionType = PermissionAction.VIEW, Description = "Quản lý lịch hẹn" },
            new() { PermissionCode = "APPOINTMENTS_EDIT", PermissionName = "Tạo mới / Check-in cho Lịch hẹn", ModuleCode = "APPOINTMENTS", ModuleName = "Lịch hẹn", ActionType = PermissionAction.EDIT, Description = "Quản lý lịch hẹn" },
            new() { PermissionCode = "APPOINTMENTS_CANCEL", PermissionName = "Hủy Lịch hẹn khi người hiến máu không đến", ModuleCode = "APPOINTMENTS", ModuleName = "Lịch hẹn", ActionType = PermissionAction.CANCEL, Description = "Quản lý lịch hẹn" },

            new() { PermissionCode = "SURVEY_VIEW", PermissionName = "Xem Bảng hỏi Online của Người hiến máu", ModuleCode = "SURVEY", ModuleName = "Khảo sát", ActionType = PermissionAction.VIEW, Description = "Quản lý khảo sát" },
            new() { PermissionCode = "SURVEY_EDIT", PermissionName = "Duyệt kết quả Bảng hỏi", ModuleCode = "SURVEY", ModuleName = "Khảo sát", ActionType = PermissionAction.EDIT, Description = "Quản lý khảo sát" },

            new() { PermissionCode = "SCREENING_VIEW", PermissionName = "Xem Danh sách chờ Khám lâm sàng / Phiếu khám chi tiết", ModuleCode = "SCREENING", ModuleName = "Khám lâm sàng", ActionType = PermissionAction.VIEW, Description = "Quản lý khám lâm sàng và sàng lọc người hiến máu" },
            new() { PermissionCode = "SCREENING_EDIT", PermissionName = "Nhập sinh hiệu và test nhanh sàng lọc", ModuleCode = "SCREENING", ModuleName = "Khám lâm sàng", ActionType = PermissionAction.EDIT, Description = "Quản lý khám lâm sàng và sàng lọc người hiến máu" },
            new() { PermissionCode = "SCREENING_APPROVE", PermissionName = "Kết luận đạt / không đạt Khám sàng lọc", ModuleCode = "SCREENING", ModuleName = "Khám lâm sàng", ActionType = PermissionAction.APPROVE, Description = "Quản lý khám lâm sàng và sàng lọc người hiến máu" },

            new() { PermissionCode = "SESSION_VIEW", PermissionName = "Xem danh sách và chi tiết Phiên lấy máu", ModuleCode = "SESSIONS", ModuleName = "Thu gom máu", ActionType = PermissionAction.VIEW, Description = "Quản lý phiên lấy máu và thu gom" },
            new() { PermissionCode = "SESSION_EDIT", PermissionName = "Thực hiện thu gom và đóng Phiên lấy máu", ModuleCode = "SESSIONS", ModuleName = "Thu gom máu", ActionType = PermissionAction.EDIT, Description = "Quản lý phiên lấy máu và thu gom" },
            new() { PermissionCode = "INVENTORY_VIEW", PermissionName = "Xem danh sách Túi máu và Vị trí kho", ModuleCode = "INVENTORY", ModuleName = "Kho máu", ActionType = PermissionAction.VIEW, Description = "Quản lý tồn kho túi máu và vị trí lưu trữ" },
            new() { PermissionCode = "INVENTORY_EDIT", PermissionName = "Tiếp nhận, lưu trữ và cập nhật trạng thái túi máu", ModuleCode = "INVENTORY", ModuleName = "Kho máu", ActionType = PermissionAction.EDIT, Description = "Quản lý tồn kho túi máu và vị trí lưu trữ" },
            new() { PermissionCode = "INVENTORY_APPROVE", PermissionName = "Duyệt giải phóng túi máu vào kho sẵn sàng", ModuleCode = "INVENTORY", ModuleName = "Kho máu", ActionType = PermissionAction.APPROVE, Description = "Quản lý tồn kho túi máu và vị trí lưu trữ" },
            new() { PermissionCode = "LAB_VIEW", PermissionName = "Xem Hàng chờ và Kết quả xét nghiệm", ModuleCode = "LAB", ModuleName = "Xét nghiệm", ActionType = PermissionAction.VIEW, Description = "Quản lý hàng chờ và kết quả xét nghiệm túi máu" },
            new() { PermissionCode = "LAB_EDIT", PermissionName = "Ghi nhận kết quả xét nghiệm túi máu", ModuleCode = "LAB", ModuleName = "Xét nghiệm", ActionType = PermissionAction.EDIT, Description = "Quản lý hàng chờ và kết quả xét nghiệm túi máu" },
            new() { PermissionCode = "LAB_APPROVE", PermissionName = "Phê duyệt kết quả xét nghiệm túi máu", ModuleCode = "LAB", ModuleName = "Xét nghiệm", ActionType = PermissionAction.APPROVE, Description = "Quản lý hàng chờ và kết quả xét nghiệm túi máu" },
            new() { PermissionCode = "PROCESSING_VIEW", PermissionName = "Xem Hàng chờ điều chế máu", ModuleCode = "PROCESSING", ModuleName = "Điều chế máu", ActionType = PermissionAction.VIEW, Description = "Quản lý danh sách túi máu chờ điều chế tách thành phần" },
            new() { PermissionCode = "PROCESSING_EDIT", PermissionName = "Thực hiện phân tách chế phẩm máu", ModuleCode = "PROCESSING", ModuleName = "Điều chế máu", ActionType = PermissionAction.EDIT, Description = "Ghi nhận phân tách túi máu thành các chế phẩm con" },

            new() { PermissionCode = "USERS_VIEW", PermissionName = "Xem danh sách Người dùng", ModuleCode = "USERS", ModuleName = "Người dùng", ActionType = PermissionAction.VIEW, Description = "Quản lý tài khoản nhân viên" },
            new() { PermissionCode = "USERS_EDIT", PermissionName = "Tạo mới / Sửa / Khóa Người dùng", ModuleCode = "USERS", ModuleName = "Người dùng", ActionType = PermissionAction.EDIT, Description = "Quản lý tài khoản nhân viên" },

            new() { PermissionCode = "ROLES_VIEW", PermissionName = "Xem Vai trò và Mã quyền", ModuleCode = "ROLES", ModuleName = "Vai trò & Phân quyền", ActionType = PermissionAction.VIEW, Description = "Quản lý vai trò và phân quyền" },
            new() { PermissionCode = "ROLES_EDIT", PermissionName = "Tạo / Sửa Vai trò và Phân quyền", ModuleCode = "ROLES", ModuleName = "Vai trò & Phân quyền", ActionType = PermissionAction.EDIT, Description = "Quản lý vai trò và phân quyền" },

            new() { PermissionCode = "DISPOSAL_VIEW", PermissionName = "Xem danh sách và chi tiết Phiếu tiêu hủy", ModuleCode = "DISPOSAL", ModuleName = "Tiêu hủy máu", ActionType = PermissionAction.VIEW, Description = "Quản lý và tra cứu phiếu tiêu hủy túi máu" },
            new() { PermissionCode = "DISPOSAL_EDIT", PermissionName = "Lập và rút phiếu đề xuất tiêu hủy", ModuleCode = "DISPOSAL", ModuleName = "Tiêu hủy máu", ActionType = PermissionAction.EDIT, Description = "Lập phiếu đề xuất tiêu hủy và rút phiếu khi còn chờ duyệt" },
            new() { PermissionCode = "DISPOSAL_APPROVE", PermissionName = "Phê duyệt / Từ chối tiêu hủy túi máu", ModuleCode = "DISPOSAL", ModuleName = "Tiêu hủy máu", ActionType = PermissionAction.APPROVE, Description = "Phê duyệt hoặc từ chối đề xuất tiêu hủy túi máu" },

            new() { PermissionCode = "BLOOD_REQUEST_VIEW", PermissionName = "Xem danh sách và chi tiết Phiếu yêu cầu máu", ModuleCode = "BLOOD_REQUEST", ModuleName = "Điều phối máu", ActionType = PermissionAction.VIEW, Description = "Xem danh sách và chi tiết phiếu yêu cầu, cấp phát máu" },
            new() { PermissionCode = "BLOOD_REQUEST_ALL_VIEW", PermissionName = "Xem Phiếu yêu cầu & Bàn giao máu toàn viện", ModuleCode = "BLOOD_REQUEST_ALL", ModuleName = "Điều phối máu (Toàn viện)", ActionType = PermissionAction.VIEW, Description = "Xem chi tiết phiếu yêu cầu và lô bàn giao máu của tất cả các khoa" },
            new() { PermissionCode = "BLOOD_REQUEST_EDIT", PermissionName = "Tạo, lưu nháp và gửi phiếu yêu cầu máu", ModuleCode = "BLOOD_REQUEST", ModuleName = "Điều phối máu", ActionType = PermissionAction.EDIT, Description = "Bác sĩ lâm sàng lập, chỉnh sửa nháp và gửi y lệnh yêu cầu máu" },
            new() { PermissionCode = "BLOOD_REQUEST_APPROVE", PermissionName = "Duyệt, giữ chỗ và cấp phát túi máu", ModuleCode = "BLOOD_REQUEST", ModuleName = "Điều phối máu", ActionType = PermissionAction.APPROVE, Description = "Ngân hàng máu duyệt phiếu yêu cầu, giữ chỗ và xuất kho cấp phát máu" },
            new() { PermissionCode = "BLOOD_REQUEST_CANCEL", PermissionName = "Hủy phiếu yêu cầu máu", ModuleCode = "BLOOD_REQUEST", ModuleName = "Điều phối máu", ActionType = PermissionAction.CANCEL, Description = "Bác sĩ lâm sàng hủy phiếu nháp hoặc phiếu đang chờ duyệt" },

            new() { PermissionCode = "BLOOD_HANDOVER_EDIT", PermissionName = "Xác nhận nhận bàn giao túi máu tại Lâm sàng", ModuleCode = "BLOOD_HANDOVER", ModuleName = "Nhận bàn giao máu", ActionType = PermissionAction.EDIT, Description = "Điều dưỡng lâm sàng quét và xác nhận tiếp nhận lô túi máu từ Ngân hàng máu" },
            new() { PermissionCode = "TRANSFUSION_EDIT", PermissionName = "Quét đối chiếu và xác nhận truyền máu tại giường", ModuleCode = "TRANSFUSION", ModuleName = "Truyền máu lâm sàng", ActionType = PermissionAction.EDIT, Description = "Điều dưỡng lâm sàng xác nhận bắt đầu / hoàn tất truyền máu cho người bệnh" },

            new() { PermissionCode = "BLOOD_RETURN_VIEW", PermissionName = "Xem danh sách và chi tiết Phiếu hoàn trả máu", ModuleCode = "BLOOD_RETURN", ModuleName = "Hoàn trả máu", ActionType = PermissionAction.VIEW, Description = "Xem danh sách và chi tiết phiếu hoàn trả túi máu" },
            new() { PermissionCode = "BLOOD_RETURN_ALL_VIEW", PermissionName = "Xem Phiếu & Lô hoàn trả máu toàn viện", ModuleCode = "BLOOD_RETURN_ALL", ModuleName = "Hoàn trả máu (Toàn viện)", ActionType = PermissionAction.VIEW, Description = "Xem danh sách và chi tiết phiếu, lô hoàn trả máu của tất cả các khoa" },
            new() { PermissionCode = "BLOOD_RETURN_EDIT", PermissionName = "Lập phiếu hoàn trả túi máu", ModuleCode = "BLOOD_RETURN", ModuleName = "Hoàn trả máu", ActionType = PermissionAction.EDIT, Description = "Lâm sàng lập phiếu hoàn trả túi máu chưa sử dụng" },
            new() { PermissionCode = "BLOOD_RETURN_APPROVE", PermissionName = "Kiểm định và xử lý túi máu hoàn trả", ModuleCode = "BLOOD_RETURN", ModuleName = "Hoàn trả máu", ActionType = PermissionAction.APPROVE, Description = "Ngân hàng máu kiểm định túi máu hoàn trả để tái nhập kho hoặc tiêu hủy" },

            new() { PermissionCode = "SYSTEM_CONFIG_EDIT", PermissionName = "Chỉnh sửa cấu hình danh mục chế phẩm y khoa", ModuleCode = "SYSTEM_CONFIG", ModuleName = "Cấu hình y khoa", ActionType = PermissionAction.EDIT, Description = "Cấu hình hạn sử dụng, dải nhiệt độ và quy tắc hoàn trả chế phẩm máu" },
            new() { PermissionCode = "AUDIT_VIEW", PermissionName = "Tra cứu và xuất Nhật ký kiểm toán hệ thống", ModuleCode = "AUDIT", ModuleName = "Nhật ký kiểm toán", ActionType = PermissionAction.VIEW, Description = "Xem, lọc và xuất CSV nhật ký kiểm toán hệ thống và vòng đời túi máu" },
        };

        foreach (var p in defaultPermissions)
        {
            var existingPermission = await context.Permissions
                .FirstOrDefaultAsync(item => item.PermissionCode == p.PermissionCode);

            if (existingPermission == null)
            {
                context.Permissions.Add(p);
            }
            else
            {
                existingPermission.PermissionName = p.PermissionName;
                existingPermission.ModuleCode = p.ModuleCode;
                existingPermission.ModuleName = p.ModuleName;
                existingPermission.ActionType = p.ActionType;
                existingPermission.Description = p.Description;
            }
        }
        await context.SaveChangesAsync();

        var defaultPermissionCodes = defaultPermissions.Select(p => p.PermissionCode).ToHashSet();
        var obsoletePermissions = await context.Permissions
            .Where(p => !defaultPermissionCodes.Contains(p.PermissionCode))
            .ToListAsync();

        if (obsoletePermissions.Count > 0)
        {
            context.Permissions.RemoveRange(obsoletePermissions);
            await context.SaveChangesAsync();
        }

        var allDbPermissions = await context.Permissions.ToListAsync();
        var permMap = allDbPermissions.ToDictionary(p => p.PermissionCode, p => p.PermissionId);

        var deprecatedClinPermissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "SCREENING_VIEW", "SCREENING_EDIT",
            "SURVEY_VIEW", "SURVEY_EDIT",
            "DONORS_VIEW", "DONORS_EDIT",
            "APPOINTMENTS_VIEW", "SESSION_VIEW"
        };

        var clinRole = await context.Roles.FirstOrDefaultAsync(r => r.RoleCode == "CLIN");
        if (clinRole != null)
        {
            var clinDonationPerms = await context.RolePermissions
                .Include(rp => rp.Permission)
                .Where(rp => rp.RoleId == clinRole.RoleId && rp.Permission != null && deprecatedClinPermissions.Contains(rp.Permission.PermissionCode))
                .ToListAsync();

            if (clinDonationPerms.Count > 0)
            {
                context.RolePermissions.RemoveRange(clinDonationPerms);
                await context.SaveChangesAsync();
            }
        }

        var defaultRolePermissions = new Dictionary<string, string[]>
        {
            ["SYS"] = new[]
            {
                "USERS_VIEW", "USERS_EDIT", "ROLES_VIEW", "ROLES_EDIT", "SYSTEM_CONFIG_EDIT", "AUDIT_VIEW"
            },
            ["MGT"] = new[]
            {
                "CAMPAIGN_VIEW", "CAMPAIGN_APPROVE", "CAMPAIGN_CANCEL",
                "DONORS_VIEW", "APPOINTMENTS_VIEW", "SURVEY_VIEW", "SCREENING_VIEW", "SESSION_VIEW", "INVENTORY_VIEW", "LAB_VIEW", "PROCESSING_VIEW",
                "DISPOSAL_VIEW", "DISPOSAL_APPROVE",
                "BLOOD_REQUEST_VIEW", "BLOOD_REQUEST_ALL_VIEW",
                "BLOOD_RETURN_VIEW", "BLOOD_RETURN_ALL_VIEW",
                "AUDIT_VIEW"
            },
            ["CLIN_DOCTOR"] = new[]
            {
                "BLOOD_REQUEST_VIEW", "BLOOD_REQUEST_EDIT", "BLOOD_REQUEST_CANCEL",
                "BLOOD_RETURN_VIEW"
            },
            ["CLIN_NURSE"] = new[]
            {
                "BLOOD_REQUEST_VIEW",
                "BLOOD_HANDOVER_EDIT", "TRANSFUSION_EDIT",
                "BLOOD_RETURN_VIEW", "BLOOD_RETURN_EDIT"
            },
            ["SCREENING_DOCTOR"] = new[]
            {
                "CAMPAIGN_VIEW", "DONORS_VIEW", "APPOINTMENTS_VIEW",
                "SURVEY_VIEW", "SURVEY_EDIT",
                "SCREENING_VIEW", "SCREENING_EDIT", "SCREENING_APPROVE"
            },
            ["PHLEBOTOMIST"] = new[]
            {
                "CAMPAIGN_VIEW",
                "DONORS_VIEW", "DONORS_EDIT",
                "APPOINTMENTS_VIEW", "APPOINTMENTS_EDIT", "APPOINTMENTS_CANCEL",
                "SURVEY_VIEW", "SCREENING_VIEW", "SCREENING_EDIT",
                "SESSION_VIEW", "SESSION_EDIT"
            },
            ["INVENTORY_TECH"] = new[]
            {
                "CAMPAIGN_VIEW", "CAMPAIGN_EDIT",
                "DONORS_VIEW", "SESSION_VIEW",
                "INVENTORY_VIEW", "INVENTORY_EDIT",
                "DISPOSAL_VIEW", "DISPOSAL_EDIT",
                "BLOOD_REQUEST_VIEW", "BLOOD_REQUEST_ALL_VIEW", "BLOOD_REQUEST_APPROVE",
                "BLOOD_RETURN_VIEW", "BLOOD_RETURN_ALL_VIEW", "BLOOD_RETURN_APPROVE"
            },
            ["LAB_TECH"] = new[]
            {
                "INVENTORY_VIEW", "LAB_VIEW", "LAB_EDIT"
            },
            ["PROCESSING_TECH"] = new[]
            {
                "INVENTORY_VIEW", "PROCESSING_VIEW", "PROCESSING_EDIT"
            },
            ["BB_HEAD"] = new[]
            {
                "CAMPAIGN_VIEW",
                "INVENTORY_VIEW", "INVENTORY_APPROVE",
                "LAB_VIEW", "LAB_APPROVE",
                "PROCESSING_VIEW",
                "DISPOSAL_VIEW", "DISPOSAL_APPROVE",
                "BLOOD_REQUEST_VIEW", "BLOOD_REQUEST_ALL_VIEW",
                "BLOOD_RETURN_VIEW", "BLOOD_RETURN_ALL_VIEW",
                "SYSTEM_CONFIG_EDIT", "AUDIT_VIEW"
            }
        };

        foreach (var (roleCode, permCodes) in defaultRolePermissions)
        {
            var role = await context.Roles.FirstOrDefaultAsync(r => r.RoleCode == roleCode);
            if (role == null) continue;

            var existingPermIds = await context.RolePermissions
                .Where(rp => rp.RoleId == role.RoleId)
                .Select(rp => rp.PermissionId)
                .ToHashSetAsync();

            // Bảo vệ cấu hình phân quyền tùy chỉnh (XC-P1-03):
            // - Role hệ thống SYS (khóa chỉnh sửa trên UI): luôn đảm bảo có đủ quyền quản trị chuẩn, không RemoveRange.
            // - Các role khác: chỉ seed mặc định khi role mới khởi tạo (chưa có bất kỳ RolePermission nào),
            //   tuyệt đối không ghi đè hoặc tự cộng trả lại quyền Admin đã tùy chỉnh trên PermissionMatrix.
            var isSystemRole = string.Equals(roleCode, "SYS", StringComparison.OrdinalIgnoreCase);
            if (!isSystemRole && existingPermIds.Count > 0)
            {
                continue;
            }

            var hasChanges = false;
            foreach (var code in permCodes)
            {
                if (permMap.TryGetValue(code, out var permId) && !existingPermIds.Contains(permId))
                {
                    context.RolePermissions.Add(new RolePermission
                    {
                        RoleId = role.RoleId,
                        PermissionId = permId,
                        CreatedAt = DateTime.UtcNow
                    });
                    hasChanges = true;
                }
            }

            if (hasChanges)
            {
                await context.SaveChangesAsync();
            }
        }

        var defaultPasswordHash = passwordHasher.HashPassword("password123");
        var adminPasswordHash = passwordHasher.HashPassword("admin123");

        var usersToSeed = new[]
        {
            new
            {
                Username = "admin",
                StaffCode = "NV00001",
                PasswordHash = adminPasswordHash,
                FullName = "Quản trị viên Hệ thống",
                Email = "admin@huyetmach175.vn",
                PhoneNumber = "0900000001",
                DepartmentCode = "DEP_ADMIN",
                RoleCode = "SYS"
            },
            new
            {
                Username = "manager",
                StaffCode = "NV00002",
                PasswordHash = defaultPasswordHash,
                FullName = "Ban Giám Đốc",
                Email = "manager@huyetmach175.vn",
                PhoneNumber = "0900000002",
                DepartmentCode = "DEP_MGT",
                RoleCode = "MGT"
            },
            // Tài khoản cũ được chuyển mượt sang vai trò chuẩn TT 26
            new
            {
                Username = "doctor",
                StaffCode = "NV00003",
                PasswordHash = defaultPasswordHash,
                FullName = "BS. Nguyễn Minh Khoa",
                Email = "doctor@huyetmach175.vn",
                PhoneNumber = "0900000003",
                DepartmentCode = "DEP_CLIN",
                RoleCode = "CLIN_DOCTOR"
            },
            new
            {
                Username = "doctor_clin",
                StaffCode = "NV00108",
                PasswordHash = defaultPasswordHash,
                FullName = "BS. Hoàng Đức Minh",
                Email = "doctor.clin@huyetmach175.vn",
                PhoneNumber = "0900000108",
                DepartmentCode = "DEP_CLIN",
                RoleCode = "CLIN_DOCTOR"
            },
            new
            {
                Username = "nurse_clin",
                StaffCode = "NV00007",
                PasswordHash = defaultPasswordHash,
                FullName = "ĐD. Trần Thanh Thảo",
                Email = "nurse.clin@huyetmach175.vn",
                PhoneNumber = "0900000007",
                DepartmentCode = "DEP_CLIN",
                RoleCode = "CLIN_NURSE"
            },
            new
            {
                Username = "doctor_screening",
                StaffCode = "NV00109",
                PasswordHash = defaultPasswordHash,
                FullName = "BS. Võ Thị Hạnh",
                Email = "doctor.screening@huyetmach175.vn",
                PhoneNumber = "0900000109",
                DepartmentCode = "DEP_DON",
                RoleCode = "SCREENING_DOCTOR"
            },
            new
            {
                Username = "donorstaff",
                StaffCode = "NV00005",
                PasswordHash = defaultPasswordHash,
                FullName = "ĐD. Phạm Thu Trang",
                Email = "donorstaff@huyetmach175.vn",
                PhoneNumber = "0900000005",
                DepartmentCode = "DEP_DON",
                RoleCode = "PHLEBOTOMIST"
            },
            new
            {
                Username = "phlebotomist",
                StaffCode = "NV00110",
                PasswordHash = defaultPasswordHash,
                FullName = "KTV. Đặng Ngọc Ánh",
                Email = "phlebotomist@huyetmach175.vn",
                PhoneNumber = "0900000110",
                DepartmentCode = "DEP_DON",
                RoleCode = "PHLEBOTOMIST"
            },
            new
            {
                Username = "bloodbank",
                StaffCode = "NV00004",
                PasswordHash = defaultPasswordHash,
                FullName = "KTV. Lê Quốc Bảo",
                Email = "bloodbank@huyetmach175.vn",
                PhoneNumber = "0900000004",
                DepartmentCode = "DEP_BBNK",
                RoleCode = "INVENTORY_TECH"
            },
            new
            {
                Username = "inventory_tech",
                StaffCode = "NV00111",
                PasswordHash = defaultPasswordHash,
                FullName = "KTV. Nguyễn Hữu Nghĩa",
                Email = "inventory.tech@huyetmach175.vn",
                PhoneNumber = "0900000111",
                DepartmentCode = "DEP_BBNK",
                RoleCode = "INVENTORY_TECH"
            },
            new
            {
                Username = "lab_tech",
                StaffCode = "NV00112",
                PasswordHash = defaultPasswordHash,
                FullName = "KTV. Bùi Lan Phương",
                Email = "lab.tech@huyetmach175.vn",
                PhoneNumber = "0900000112",
                DepartmentCode = "DEP_BBNK",
                RoleCode = "LAB_TECH"
            },
            new
            {
                Username = "processing_tech",
                StaffCode = "NV00113",
                PasswordHash = defaultPasswordHash,
                FullName = "KTV. Trịnh Quang Huy",
                Email = "processing.tech@huyetmach175.vn",
                PhoneNumber = "0900000113",
                DepartmentCode = "DEP_BBNK",
                RoleCode = "PROCESSING_TECH"
            },
            new
            {
                Username = "bb_head",
                StaffCode = "NV00114",
                PasswordHash = defaultPasswordHash,
                FullName = "BSCKII. Phan Gia Kiệt",
                Email = "bb.head@huyetmach175.vn",
                PhoneNumber = "0900000114",
                DepartmentCode = "DEP_BBNK",
                RoleCode = "BB_HEAD"
            },
            new
            {
                Username = "disposal_tester",
                StaffCode = "NV00099",
                PasswordHash = defaultPasswordHash,
                FullName = "KTV. Vũ Hải Đăng",
                Email = "disposal_tester@huyetmach175.vn",
                PhoneNumber = "0900000099",
                DepartmentCode = "DEP_BBNK",
                RoleCode = "INVENTORY_TECH"
            }
        };

        var rolesByCode = await context.Roles.ToDictionaryAsync(r => r.RoleCode, r => r);
        var legacyRoleIds = rolesByCode
            .Where(kv => legacyDeactivatedRoleCodes.Contains(kv.Key))
            .Select(kv => kv.Value.RoleId)
            .ToHashSet();

        foreach (var u in usersToSeed)
        {
            var deptId = deptDict[u.DepartmentCode];
            var user = await context.Users.FirstOrDefaultAsync(item => item.Username == u.Username);
            if (user == null)
            {
                // Chống trùng unique constraint (staff_code / email / phone_number) với dữ liệu người dùng tự tạo trên DB dev
                var staffCodeTaken = await context.Users.AnyAsync(item => item.StaffCode == u.StaffCode);
                var emailTaken = await context.Users.AnyAsync(item => item.Email == u.Email);
                var phoneTaken = await context.Users.AnyAsync(item => item.PhoneNumber == u.PhoneNumber);

                if (staffCodeTaken || emailTaken || phoneTaken)
                {
                    continue;
                }

                user = new User
                {
                    DepartmentId = deptId,
                    Username = u.Username,
                    StaffCode = u.StaffCode,
                    PasswordHash = u.PasswordHash,
                    FullName = u.FullName,
                    Email = u.Email,
                    PhoneNumber = u.PhoneNumber,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };
                context.Users.Add(user);
                await context.SaveChangesAsync();
            }
            else
            {
                user.DepartmentId = deptId;
                if (string.IsNullOrEmpty(user.StaffCode))
                {
                    user.StaffCode = u.StaffCode;
                }
                await context.SaveChangesAsync();
            }

            var targetRole = rolesByCode[u.RoleCode];
            var existingUserRoles = await context.UserRoles
                .Where(ur => ur.UserId == user.UserId)
                .ToListAsync();

            var legacyLinks = existingUserRoles.Where(ur => legacyRoleIds.Contains(ur.RoleId)).ToList();
            if (legacyLinks.Count > 0)
            {
                context.UserRoles.RemoveRange(legacyLinks);
            }

            var hasTargetRole = existingUserRoles.Any(ur => ur.RoleId == targetRole.RoleId);
            if (!hasTargetRole)
            {
                context.UserRoles.Add(new UserRole
                {
                    UserId = user.UserId,
                    RoleId = targetRole.RoleId,
                    CreatedAt = DateTime.UtcNow
                });
            }

            if (legacyLinks.Count > 0 || !hasTargetRole)
            {
                await context.SaveChangesAsync();
            }
        }

        // Chuyển tiếp mọi tài khoản tùy chỉnh còn giữ vai trò cũ (CLIN/BBNK/DON) sang vai trò mới mặc định trước khi tắt role cũ
        var legacyFallbackMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["CLIN"] = "CLIN_DOCTOR",
            ["BBNK"] = "INVENTORY_TECH",
            ["DON"] = "PHLEBOTOMIST"
        };

        foreach (var (legacyCode, fallbackCode) in legacyFallbackMap)
        {
            if (!rolesByCode.TryGetValue(legacyCode, out var legacyRole) ||
                !rolesByCode.TryGetValue(fallbackCode, out var fallbackRole))
            {
                continue;
            }

            var remainingLinks = await context.UserRoles
                .Where(ur => ur.RoleId == legacyRole.RoleId)
                .ToListAsync();

            if (remainingLinks.Count > 0)
            {
                var affectedUserIds = remainingLinks.Select(ur => ur.UserId).Distinct().ToList();
                var usersAlreadyWithFallback = await context.UserRoles
                    .Where(ur => affectedUserIds.Contains(ur.UserId) && ur.RoleId == fallbackRole.RoleId)
                    .Select(ur => ur.UserId)
                    .ToHashSetAsync();

                foreach (var uid in affectedUserIds)
                {
                    if (!usersAlreadyWithFallback.Contains(uid))
                    {
                        context.UserRoles.Add(new UserRole
                        {
                            UserId = uid,
                            RoleId = fallbackRole.RoleId,
                            CreatedAt = DateTime.UtcNow
                        });
                    }
                }

                context.UserRoles.RemoveRange(remainingLinks);
                await context.SaveChangesAsync();
            }

            if (legacyRole.IsActive)
            {
                legacyRole.IsActive = false;
                await context.SaveChangesAsync();
            }
        }
    }
}
