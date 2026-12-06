namespace SIMS.Models;

// Kết quả nghiệp vụ của SubjectService; Controller dựa vào đây để hiện lỗi đúng ô hoặc thông báo.
public enum SubjectResult
{
    Success,
    NotFound,
    DuplicateCode,
    MajorNotFound,
    InvalidPrerequisite,
    InUse
}
