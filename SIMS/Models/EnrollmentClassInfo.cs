namespace SIMS.Models;

// Thông tin lớp cần cho quy tắc ghi danh. MajorId đã lấy theo môn nếu lớp cũ chưa lưu ngành.
public sealed record EnrollmentClassInfo(
    int ClassId,
    string Code,
    int MajorId,
    int Capacity,
    DateTime? StartDate,
    DateTime? EndDate,
    int StoredStatus);
