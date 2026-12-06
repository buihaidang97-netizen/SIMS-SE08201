namespace SIMS.Models;

// Repository ánh xạ IsEligible từ Enrollment.Status == "Active"; phần lớp/ghi danh do Hiếu phụ trách.
public sealed record AttendanceEnrollmentDto(
    int ClassRoomId, int StudentId, string? StudentCode, string FullName, string Role, bool IsEligible);
