namespace SIMS.Models;

public sealed record CourseReportRow(string MajorCode, string MajorName, int SubjectCount, int ClassCount, int StudentCount, double? AverageScore10);
