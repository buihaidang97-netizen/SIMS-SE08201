namespace SIMS.Models;

public sealed record AttendanceStudentDto(int StudentId, string? StudentCode, string FullName, string? Status, string? Note = null);
