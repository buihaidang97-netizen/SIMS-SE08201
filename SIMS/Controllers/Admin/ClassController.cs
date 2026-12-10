using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers.Admin;

[Authorize(Roles = Roles.Admin)]
public class ClassController : Controller
{
    private readonly IClassService _classes;
    private readonly IClassSessionService _sessions;
    private readonly IEnrollmentService _enrollments;

    public ClassController(IClassService classes, IClassSessionService sessions, IEnrollmentService enrollments)
    {
        _classes = classes;
        _sessions = sessions;
        _enrollments = enrollments;
    }

    public async Task<IActionResult> Index(string? q, int? major, int? subject, string? semester, ClassQuickFilter filter = ClassQuickFilter.All) =>
        View(await _classes.GetListAsync(q, major, subject, semester, filter));

    [HttpGet]
    public async Task<IActionResult> Create() => View(await WithOptionsAsync(new ClassFormViewModel()));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ClassFormViewModel form)
    {
        if (form.StartDate == null)
            ModelState.AddModelError(nameof(form.StartDate), "Chọn ngày bắt đầu");
        if (form.RoomId == null)
            ModelState.AddModelError(nameof(form.RoomId), "Chọn phòng học");
        if (form.Picks.Count == 0)
            ModelState.AddModelError(string.Empty, "Chọn ít nhất 1 ô (Thứ + Ca) trên thời khóa biểu");
        if (!ModelState.IsValid)
            return View(await WithOptionsAsync(form));

        var schedule = new ClassScheduleRequest(form.StartDate!.Value, form.TotalSessions, form.RoomId!.Value, form.Picks, form.ConfirmConflicts);
        var result = await _classes.CreateAsync(ToEntity(form), schedule);
        if (result.Result != ClassResult.Success)
        {
            AddError(result);
            form.Conflicts = result.ConflictList;
            return View(await WithOptionsAsync(form));
        }

        TempData["Success"] = $"Đã mở lớp {form.Code.Trim().ToUpperInvariant()} với {form.TotalSessions} buổi học.";
        if (result.ConflictList.Count > 0)
            TempData["Warning"] = $"Lớp được tạo dù trùng lịch {result.ConflictList.Count} buổi. Hãy đổi lịch các buổi trùng trong bảng buổi học.";
        return RedirectToAction(nameof(Details), new { id = result.ClassId });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var classRoom = await _classes.GetByIdAsync(id);
        if (classRoom == null) return NotFound();

        return View(await WithOptionsAsync(new ClassFormViewModel
        {
            ClassId = classRoom.ClassId,
            Code = classRoom.Code,
            Name = classRoom.Name,
            MajorId = classRoom.MajorId ?? 0,
            SubjectId = classRoom.SubjectId,
            TeacherId = classRoom.TeacherId,
            Capacity = classRoom.Capacity,
            Semester = classRoom.Semester
        }));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(ClassFormViewModel form)
    {
        if (!ModelState.IsValid)
            return View(await WithOptionsAsync(form));

        var result = await _classes.UpdateAsync(ToEntity(form));
        if (result.Result == ClassResult.NotFound) return NotFound();
        if (result.Result != ClassResult.Success)
        {
            AddError(result);
            form.Conflicts = result.ConflictList;
            return View(await WithOptionsAsync(form));
        }

        TempData["Success"] = $"Đã cập nhật lớp {form.Code.Trim().ToUpperInvariant()}.";
        return RedirectToAction(nameof(Details), new { id = form.ClassId });
    }

    /// <summary>Chi tiết lớp + khối xếp SV (q: từ khóa, major: ngành lọc – bỏ trống = ngành của lớp, 0 = tất cả).</summary>
    public async Task<IActionResult> Details(int id, string? q = null, int? major = null)
    {
        var detail = await _classes.GetDetailAsync(id);
        var panel = detail == null ? null : await _enrollments.GetPanelAsync(id, q, major);
        return detail == null || panel == null ? NotFound() : View(new ClassDetailPageViewModel(detail, panel));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _classes.DeleteAsync(id);
        if (result == ClassResult.Success)
            TempData["Success"] = "Đã xóa lớp học.";
        else
            TempData["Error"] = result == ClassResult.InUse
                ? "Không thể xóa: lớp đã có sinh viên, bài tập, thông báo hoặc điểm danh. Lớp sẽ tự đóng sau buổi học cuối."
                : "Không tìm thấy lớp học.";

        return RedirectToAction(nameof(Index));
    }

    /// <summary>Ô bận cho thời khóa biểu (JSON): buổi của lớp khác trùng phòng hoặc trùng giảng viên.</summary>
    [HttpGet]
    public async Task<IActionResult> Busy(int? roomId, int? teacherId, DateTime from, DateTime to, int? excludeClassId)
    {
        var busy = await _classes.GetBusyAsync(roomId, teacherId, from, to, excludeClassId);
        return Json(busy.Select(b => new { date = b.Date.ToString("yyyy-MM-dd"), slot = b.SlotNumber, classCode = b.ClassCode, reason = b.Reason }));
    }

    [HttpGet]
    public async Task<IActionResult> Reschedule(int id)
    {
        var session = await _sessions.GetSessionAsync(id);
        if (session == null) return NotFound();

        return View(await WithOptionsAsync(new RescheduleSessionViewModel
        {
            SessionId = session.SessionId,
            NewDate = session.Date,
            SlotNumber = session.SlotNumber ?? 0,
            RoomId = session.RoomId ?? 0,
            Session = session
        }));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reschedule(RescheduleSessionViewModel form)
    {
        form.Session = await _sessions.GetSessionAsync(form.SessionId);
        if (form.Session == null) return NotFound();
        if (!ModelState.IsValid)
            return View(await WithOptionsAsync(form));

        var actorId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var result = await _sessions.RescheduleAsync(actorId,
            new RescheduleRequest(form.SessionId, form.NewDate!.Value, form.SlotNumber, form.RoomId, form.Reason));

        switch (result.Result)
        {
            case ClassResult.NotFound:
                return NotFound();
            case ClassResult.SessionLocked:
                TempData["Error"] = "Không thể đổi lịch: buổi học đã điểm danh hoặc lớp đã kết thúc.";
                return RedirectToAction(nameof(Details), new { id = form.Session.ClassId });
            case ClassResult.ScheduleConflict:
            case ClassResult.InvalidSchedule:
                AddError(result);
                form.Conflicts = result.ConflictList;
                return View(await WithOptionsAsync(form));
        }

        TempData["Success"] = result.NotificationSent
            ? $"Đã đổi lịch buổi {form.Session.Number} và gửi thông báo tới sinh viên lớp {form.Session.ClassCode}."
            : $"Đã đổi lịch buổi {form.Session.Number}. Chưa gửi được thông báo (lớp chưa có sinh viên).";
        return RedirectToAction(nameof(Details), new { id = form.Session.ClassId });
    }

    private void AddError(ClassOperationResult result)
    {
        var (key, message) = result.Result switch
        {
            ClassResult.DuplicateCode => (nameof(ClassFormViewModel.Code), "Mã lớp đã tồn tại"),
            ClassResult.MajorNotFound => (nameof(ClassFormViewModel.MajorId), "Chuyên ngành không tồn tại"),
            ClassResult.SubjectNotFound => (nameof(ClassFormViewModel.SubjectId), "Môn học không tồn tại"),
            ClassResult.SubjectNotInMajor => (nameof(ClassFormViewModel.SubjectId), "Môn học không thuộc chuyên ngành đã chọn"),
            ClassResult.InvalidTeacher => (nameof(ClassFormViewModel.TeacherId), "Giảng viên không hợp lệ hoặc đã ngừng hoạt động"),
            ClassResult.CapacityBelowEnrolled => (nameof(ClassFormViewModel.Capacity), "Sức chứa nhỏ hơn số sinh viên đang học"),
            ClassResult.InvalidSchedule => (string.Empty, "Lịch học không hợp lệ: kiểm tra phòng, ca và các ô đã chọn"),
            ClassResult.ScheduleConflict => (string.Empty, $"Lịch bị trùng {result.ConflictList.Count} buổi (xem bảng bên dưới)"),
            _ => (string.Empty, "Không lưu được, vui lòng thử lại")
        };
        ModelState.AddModelError(key, message);
    }

    private async Task<ClassFormViewModel> WithOptionsAsync(ClassFormViewModel form)
    {
        form.Options = await _classes.GetFormOptionsAsync();
        return form;
    }

    private async Task<RescheduleSessionViewModel> WithOptionsAsync(RescheduleSessionViewModel form)
    {
        form.Options = await _classes.GetFormOptionsAsync();
        return form;
    }

    private static ClassRoom ToEntity(ClassFormViewModel form) => new()
    {
        ClassId = form.ClassId,
        Code = form.Code,
        Name = form.Name,
        MajorId = form.MajorId,
        SubjectId = form.SubjectId,
        TeacherId = form.TeacherId,
        Capacity = form.Capacity,
        Semester = form.Semester
    };
}
