namespace SIMS.Models;

// Thông tin người dùng cần cho quy tắc ghi danh (vai trò, trạng thái, ngành).
public sealed record EnrollmentStudentInfo(
    int UserId,
    string? StudentCode,
    string FullName,
    string Role,
    string Status,
    int? MajorId);
