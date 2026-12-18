using Microsoft.EntityFrameworkCore;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

// ============================================================================
// [TRUY VẤN DÙNG CHUNG] - "Ai là sinh viên hợp lệ của lớp?"
// Extension method ActiveStudentEnrollments() được dùng ở AssignmentRepository, SubmissionRepository, ReportRepository...
// Điều kiện: Enrollment.Status đúng "Active" VÀ User.Role đúng "STUDENT".
// ============================================================================

/// <summary>
/// Truy vấn dùng chung của module bài tập. So sánh Status/Role bằng collation nhị phân + độ dài,
/// giống module điểm danh: "active" hoặc "Active " không được coi là ghi danh hợp lệ.
/// </summary>
internal static class CourseworkQueries
{
    // Collation NHỊ PHÂN: so sánh phân biệt hoa/thường tuyệt đối (mặc định SQL Server không phân biệt).
    private const string Binary = "Latin1_General_100_BIN2";

    // "this SimsDbContext db" = extension method -> gọi được kiểu _db.ActiveStudentEnrollments().
    // DataLength tính theo byte; nvarchar 2 byte/ký tự: "Active" = 6 ký tự = 12 byte, "STUDENT" = 7 ký tự = 14 byte
    // -> chặn cả trường hợp có khoảng trắng thừa ở cuối (SQL Server bỏ qua khoảng trắng cuối khi so sánh "=").
    public static IQueryable<Enrollment> ActiveStudentEnrollments(this SimsDbContext db) =>
        from enrollment in db.Enrollments.AsNoTracking()
        join user in db.Users.AsNoTracking() on enrollment.UserId equals user.UserId
        where EF.Functions.Collate(enrollment.Status, Binary) == "Active" && EF.Functions.DataLength(enrollment.Status) == 12
              && EF.Functions.Collate(user.Role, Binary) == Roles.Student && EF.Functions.DataLength(user.Role) == 14
        select enrollment;
}
