using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Models;

namespace SIMS.Controllers;

// Khung điều hướng cho các module nhóm khác phụ trách. Mỗi action hiện trang
// "đang phát triển" để giao diện đủ 3 role; thành viên phụ trách sẽ thay bằng
// controller thật của mình theo quy ước trong docs/.
// [PHẦN CỦA THẮNG trong file này]: 4 action Assignments / Grades / Reports / Materials
// -> link menu cũ /Modules/... vẫn chạy, tự CHUYỂN HƯỚNG tới controller thật theo vai trò.
[Authorize]
public class ModulesController : Controller
{

    // /Modules/Assignments: SV -> /Submission (bài tập của tôi); GV/Admin -> /Assignment (quản lý bài tập).
    public IActionResult Assignments() => User.IsInRole(SIMS.SimsDB.Entities.Roles.Student)
        ? RedirectToAction("Index", "Submission") : RedirectToAction("Index", "Assignment");
    // /Modules/Grades: SV -> /Submission/Grades (bảng điểm); GV/Admin -> /Report (báo cáo điểm).
    public IActionResult Grades() => User.IsInRole(SIMS.SimsDB.Entities.Roles.Student)
        ? RedirectToAction("Grades", "Submission") : RedirectToAction("Index", "Report");
    // /Modules/Reports: SV -> bảng điểm; GV/Admin -> /Report.
    public IActionResult Reports() => User.IsInRole(SIMS.SimsDB.Entities.Roles.Student)
        ? RedirectToAction("Grades", "Submission") : RedirectToAction("Index", "Report");
    // /Modules/Materials: Admin -> trang giới thiệu; GV/SV -> /Material.
    public IActionResult Materials() => User.IsInRole(SIMS.SimsDB.Entities.Roles.Admin)
        ? Frame("Học liệu", "THẮNG", "Học liệu do giảng viên đăng theo môn; Admin xem thống kê tại Báo cáo.")
        : RedirectToAction("Index", "Material");

    public IActionResult Attendance()
    {
        if (User.IsInRole(SIMS.SimsDB.Entities.Roles.Teacher))
            return RedirectToAction("Index", "Attendance");
        if (User.IsInRole(SIMS.SimsDB.Entities.Roles.Student))
            return RedirectToAction("History", "StudentLearning");

        return Frame("Điểm danh", "NGỌC", "Điểm danh theo buổi, trạng thái Có mặt/Vắng/Muộn.");
    }
    public IActionResult Schedule() => User.IsInRole(SIMS.SimsDB.Entities.Roles.Student)
        ? RedirectToAction("Schedule", "StudentLearning") : Forbid();

    private IActionResult Frame(string title, string owner, string note)
    {
        ViewData["Title"] = title;
        return View("Placeholder", new PlaceholderInfo(owner, note));
    }
}
