namespace SIMS.Models;

// Sinh viên trong lớp kèm tổng số buổi Có mặt / Muộn / Vắng.
public sealed record TeacherClassStudentDto(int UserId, string? StudentCode, string FullName, string Email, int Present, int Late, int Absent);
