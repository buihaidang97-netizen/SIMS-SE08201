namespace SIMS.SimsDB.Entities;

public class User
{
    public int UserId { get; set; }
    public string? StudentCode { get; set; }
    public int? MajorId { get; set; }
    public string Role { get; set; } = Roles.Student;
    public string Email { get; set; } = "";
    public string HashPassword { get; set; } = "";
    public string FullName { get; set; } = "";
    public DateTime? DateOfBirth { get; set; }
    public int? Gender { get; set; }
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? Avatar { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? UpdatedAt { get; set; }

    // Trạng thái tài khoản (Active/Inactive). Dùng cho quy tắc ghi danh "sinh viên đang active".
    public string Status { get; set; } = UserStatuses.Active;
}

public static class UserStatuses
{
    public const string Active = "Active";
    public const string Inactive = "Inactive";
    public const string Pending = "Pending";
    public const string Rejected = "Rejected";

    public static readonly string[] All = { Active, Inactive, Pending, Rejected };
    public static readonly string[] InSystem = { Active, Inactive };
    public static readonly string[] RegistrationQueue = { Pending, Rejected };
}

public static class Roles
{
    public const string Admin = "ADMIN";
    public const string Teacher = "TEACHER";
    public const string Student = "STUDENT";

    public static readonly string[] All = { Admin, Teacher, Student };
}
