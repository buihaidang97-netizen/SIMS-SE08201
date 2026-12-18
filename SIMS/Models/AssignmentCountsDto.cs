// khai báo namespace model
namespace SIMS.Models;

// thống kê bài tập: sĩ số, số bài đã nộp, số bài đã chấm
public sealed record AssignmentCountsDto(int StudentCount, int SubmittedCount, int GradedCount);
