namespace SIMS.Models;

public sealed record AttendanceReportRow(string StudentName, string? StudentCode, string SubjectName, string ClassCode, string Status, DateTime Date);
