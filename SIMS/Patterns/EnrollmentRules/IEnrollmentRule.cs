using SIMS.Models;

namespace SIMS.Patterns.EnrollmentRules;

/// <summary>
/// Một quy tắc ghi danh (SRP: mỗi class kiểm tra đúng một điều kiện).
/// EnrollmentService chạy lần lượt các quy tắc đã đăng ký theo thứ tự DI và dừng ở quy tắc đầu tiên
/// bị vi phạm. Thêm quy tắc mới = thêm class + 1 dòng DI, không sửa Service hay Controller (OCP).
/// </summary>
public interface IEnrollmentRule
{
    /// <summary>Trả về null nếu sinh viên đạt quy tắc, ngược lại trả lý do bị từ chối.</summary>
    EnrollmentResult? Check(EnrollmentContext context, EnrollmentStudentInfo student);
}
