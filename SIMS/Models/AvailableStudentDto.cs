namespace SIMS.Models;

// Sinh viên có thể xếp vào lớp (khối "Xếp sinh viên vào lớp").
public sealed record AvailableStudentDto(int UserId, string? StudentCode, string FullName, string Email, string? MajorCode);
