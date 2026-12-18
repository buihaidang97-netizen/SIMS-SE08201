namespace SIMS.Models;

// [DÒNG BÁO CÁO CHUYÊN CẦN] Status: P = có mặt, L = đi muộn, A = vắng (ReportRepository.GetAttendanceRowsAsync).
public sealed record AttendanceReportRow(string StudentName, string? StudentCode, string SubjectName, string ClassCode, string Status, DateTime Date);
