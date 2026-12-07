namespace SIMS.Models;

// Thông tin đầu trang chi tiết lớp (kèm TeacherId để kiểm tra quyền).
public sealed record TeacherClassHeadRow(
    int ClassId,
    string Code,
    int? TeacherId,
    string SubjectCode,
    string SubjectName,
    string? MajorCode,
    string? MajorName,
    DateTime? StartDate,
    DateTime? EndDate,
    int StoredStatus);
