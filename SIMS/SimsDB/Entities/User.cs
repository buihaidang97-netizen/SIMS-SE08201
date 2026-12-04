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
}

public static class Roles
{
    public const string Admin = "ADMIN";
    public const string Teacher = "TEACHER";
    public const string Student = "STUDENT";

    public static readonly string[] All = { Admin, Teacher, Student };
}
