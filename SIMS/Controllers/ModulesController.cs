using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Models;

namespace SIMS.Controllers;

// Khung điều hướng cho các module nhóm khác phụ trách. Mỗi action hiện trang
// "đang phát triển" để giao diện đủ 3 role; thành viên phụ trách sẽ thay bằng
// controller thật của mình theo quy ước trong docs/.
[Authorize]
public class ModulesController : Controller
{
    public IActionResult Classes() => Frame("Lớp học", "HIẾU", "Mở lớp theo môn, gán giảng viên, thời gian học.");
    public IActionResult Enrollments() => Frame("Ghi danh", "HIẾU", "Sinh viên ghi danh lớp, kiểm tra giới hạn tín chỉ.");

    public IActionResult Assignments() => User.IsInRole(SIMS.SimsDB.Entities.Roles.Student)
        ? RedirectToAction("Index", "Submission") : RedirectToAction("Index", "Assignment");
    public IActionResult Grades() => User.IsInRole(SIMS.SimsDB.Entities.Roles.Student)
        ? RedirectToAction("Grades", "Submission") : RedirectToAction("Index", "Report");
    public IActionResult Reports() => User.IsInRole(SIMS.SimsDB.Entities.Roles.Student)
        ? RedirectToAction("Grades", "Submission") : RedirectToAction("Index", "Report");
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
