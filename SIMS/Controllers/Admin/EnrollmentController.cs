using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers.Admin;

/// <summary>Xếp / xóa sinh viên khỏi lớp từ trang Chi tiết lớp. Xử lý xong luôn quay về trang đó kèm thông báo.</summary>
[Authorize(Roles = Roles.Admin)]
public class EnrollmentController : Controller
{
    // Số SV bị từ chối liệt kê tên trong thông báo; còn lại chỉ ghi "và N SV khác".
    private const int MaxRejectedListed = 10;

    private readonly IEnrollmentService _enrollments;

    public EnrollmentController(IEnrollmentService enrollments)
    {
        _enrollments = enrollments;
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Enroll(int classId, int[]? userIds, string? q, int? major)
    {
        if (userIds == null || userIds.Length == 0)
        {
            TempData["Error"] = "Chọn ít nhất 1 sinh viên để xếp vào lớp.";
            return BackToClass(classId, q, major);
        }

        var batch = await _enrollments.EnrollAsync(classId, userIds);
        switch (batch.Result)
        {
            case EnrollmentResult.ClassNotFound:
                return NotFound();
            case EnrollmentResult.ClassClosed:
                TempData["Error"] = "Không thể xếp sinh viên: lớp đã kết thúc.";
                return BackToClass(classId, q, major);
            case EnrollmentResult.ConcurrencyConflict:
                TempData["Error"] = "Danh sách lớp vừa thay đổi ở phiên khác, chưa xếp sinh viên nào. Vui lòng thử lại.";
                return BackToClass(classId, q, major);
        }

        if (batch.AcceptedCount > 0)
            TempData["Success"] = $"Đã xếp {batch.AcceptedCount} sinh viên vào lớp.";
        var rejected = batch.Rejected;
        if (rejected.Count > 0)
        {
            var listed = string.Join("; ", rejected.Take(MaxRejectedListed).Select(r => $"[{r.StudentCode ?? "—"}] {r.FullName}: {Reason(r.Result)}"));
            var more = rejected.Count > MaxRejectedListed ? $"; và {rejected.Count - MaxRejectedListed} SV khác" : "";
            TempData["Warning"] = $"{rejected.Count} sinh viên bị từ chối – {listed}{more}.";
        }
        return BackToClass(classId, q, major);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int classId, int userId)
    {
        var result = await _enrollments.RemoveAsync(classId, userId);
        if (result == EnrollmentResult.ClassNotFound)
            return NotFound();

        if (result == EnrollmentResult.Success)
            TempData["Success"] = "Đã xóa sinh viên khỏi lớp.";
        else
            TempData["Error"] = result switch
            {
                EnrollmentResult.HasLearningData => "Không thể xóa: sinh viên đã có điểm danh hoặc bài nộp trong lớp.",
                EnrollmentResult.ClassClosed => "Không thể xóa: lớp đã kết thúc.",
                _ => "Sinh viên không có trong lớp."
            };
        return BackToClass(classId, null, null);
    }

    /// <summary>Lý do bị từ chối hiển thị cho người dùng.</summary>
    public static string Reason(EnrollmentResult result) => result switch
    {
        EnrollmentResult.StudentNotFound => "không phải tài khoản sinh viên",
        EnrollmentResult.StudentInactive => "tài khoản không hoạt động",
        EnrollmentResult.MajorMismatch => "khác ngành với lớp",
        EnrollmentResult.AlreadyEnrolled => "đã có trong lớp",
        EnrollmentResult.ClassFull => "lớp đã đủ sĩ số",
        _ => "không hợp lệ"
    };

    // Giữ bộ lọc của khối xếp SV khi quay lại trang chi tiết.
    private RedirectToActionResult BackToClass(int classId, string? q, int? major) =>
        RedirectToAction(nameof(ClassController.Details), "Class", new { id = classId, q, major });
}
