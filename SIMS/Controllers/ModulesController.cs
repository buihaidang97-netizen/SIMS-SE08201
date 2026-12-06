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
    public IActionResult Majors() => Frame("Chuyên ngành", "HIẾU", "Thêm/sửa chuyên ngành và gán môn học cho ngành.");
    public IActionResult Subjects() => Frame("Môn học", "HIẾU", "Danh mục môn học, số tín chỉ, mô tả.");
    public IActionResult Classes() => Frame("Lớp học", "HIẾU", "Mở lớp theo môn, gán giảng viên, thời gian học.");
    public IActionResult Enrollments() => Frame("Ghi danh", "HIẾU", "Sinh viên ghi danh lớp, kiểm tra giới hạn tín chỉ.");

    public IActionResult Assignments() => Frame("Bài tập & chấm điểm", "THẮNG", "Giao bài (tự luận/quiz), nộp bài và chấm điểm.");
    public IActionResult Grades() => Frame("Bảng điểm", "THẮNG", "Xem điểm từng bài, điểm tổng kết của sinh viên.");
    public IActionResult Reports() => Frame("Thống kê & báo cáo", "THẮNG", "Báo cáo kết quả học tập, xuất file theo định dạng.");
    public IActionResult Materials() => Frame("Học liệu", "THẮNG", "Tài liệu môn học do giảng viên đăng tải.");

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
