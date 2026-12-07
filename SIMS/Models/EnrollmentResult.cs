namespace SIMS.Models;

// Kết quả nghiệp vụ ghi danh; Controller dựa vào đây để hiện thông báo đúng lý do.
public enum EnrollmentResult
{
    Success,
    ClassNotFound,
    ClassClosed,
    StudentNotFound,
    StudentInactive,
    MajorMismatch,
    AlreadyEnrolled,
    ClassFull,
    NotEnrolled,
    HasLearningData,
    ConcurrencyConflict
}
