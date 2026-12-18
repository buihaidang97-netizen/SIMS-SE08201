namespace SIMS.Models;

// [DÒNG BÁO CÁO KHÓA HỌC THEO NGÀNH - Admin] Số môn, số lớp, số SV và điểm TB thang 10 của ngành.
public sealed record CourseReportRow(string MajorCode, string MajorName, int SubjectCount, int ClassCount, int StudentCount, double? AverageScore10);
