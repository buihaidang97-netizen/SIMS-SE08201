namespace SIMS.Models;

// Kết quả xếp lớp của một sinh viên trong lô.
public sealed record EnrollmentOutcomeDto(int UserId, string? StudentCode, string FullName, EnrollmentResult Result);
