namespace HuyetMach175.Modules.Auth.DTOs.Auth;

public class UserInfoDto 
{
    public Guid UserId { get; set; }
    public string StaffCode { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; } = string.Empty;
    public Guid DepartmentId { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public List<string> Roles { get; set; } = new List<string>();
    public Dictionary<string, string> RoleNames { get; set; } = new Dictionary<string, string>();
    public List<string> Permissions { get; set; } = new List<string>();
}