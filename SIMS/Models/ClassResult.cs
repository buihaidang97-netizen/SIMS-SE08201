namespace SIMS.Models;

// Kết quả nghiệp vụ của ClassService; Controller dựa vào đây để hiện lỗi đúng ô hoặc thông báo.
public enum ClassResult
{
    Success,
    NotFound,
    DuplicateCode,
    MajorNotFound,
    SubjectNotFound,
    SubjectNotInMajor,
    InvalidTeacher,
    InvalidSchedule,
    ScheduleConflict,
    CapacityBelowEnrolled,
    SessionLocked,
    InUse
}
