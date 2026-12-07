namespace SIMS.Models;

/// <summary>Sĩ số (Student Active), số bài đã nộp và đã có điểm của một bài tập.</summary>
public sealed record AssignmentCountsDto(int StudentCount, int SubmittedCount, int GradedCount);
