namespace SIMS.Models;

// Sinh viên đang học trong lớp (trang chi tiết, chỉ đọc).
public sealed record ClassStudentDto(int UserId, string? StudentCode, string FullName, string Email);
