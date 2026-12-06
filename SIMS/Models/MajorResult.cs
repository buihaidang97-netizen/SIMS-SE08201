namespace SIMS.Models;

// Kết quả nghiệp vụ của MajorService; Controller dựa vào đây để hiện thông báo,
// Service không ném exception cho các trường hợp người dùng nhập sai.
public enum MajorResult
{
    Success,
    NotFound,
    DuplicateCode,
    InUse
}
