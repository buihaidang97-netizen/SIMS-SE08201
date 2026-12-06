namespace SIMS.Models;

public sealed record SaveAttendanceStudentRequest(int StudentId, string? Status, string? Note = null);
