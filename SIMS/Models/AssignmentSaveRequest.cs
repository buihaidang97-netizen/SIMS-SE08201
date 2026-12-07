namespace SIMS.Models;

/// <summary>Dữ liệu tạo/sửa bài tập; AssignmentId null khi tạo mới. Người thực hiện truyền riêng từ cookie.</summary>
public sealed record AssignmentSaveRequest(
    int? AssignmentId,
    int ClassId,
    string? Title,
    string? Type,
    string? Description,
    DateTime? Deadline,
    double MaxScore,
    bool ShowAnswers,
    bool RemoveAttachment,
    IReadOnlyList<QuestionInput> Questions);
