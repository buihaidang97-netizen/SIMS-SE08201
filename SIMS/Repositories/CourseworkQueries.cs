using Microsoft.EntityFrameworkCore;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

/// <summary>
/// Truy vấn dùng chung của module bài tập. So sánh Status/Role bằng collation nhị phân + độ dài,
/// giống module điểm danh: "active" hoặc "Active " không được coi là ghi danh hợp lệ.
/// </summary>
internal static class CourseworkQueries
{
    private const string Binary = "Latin1_General_100_BIN2";

    public static IQueryable<Enrollment> ActiveStudentEnrollments(this SimsDbContext db) =>
        from enrollment in db.Enrollments.AsNoTracking()
        join user in db.Users.AsNoTracking() on enrollment.UserId equals user.UserId
        where EF.Functions.Collate(enrollment.Status, Binary) == "Active" && EF.Functions.DataLength(enrollment.Status) == 12
              && EF.Functions.Collate(user.Role, Binary) == Roles.Student && EF.Functions.DataLength(user.Role) == 14
        select enrollment;
}
