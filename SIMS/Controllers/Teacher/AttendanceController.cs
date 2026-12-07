using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers.Teacher;

[Authorize(Roles = Roles.Teacher)]
public class AttendanceController : Controller
{
    private readonly IAttendanceService _attendance;

    public AttendanceController(IAttendanceService attendance)
    {
        _attendance = attendance;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? classRoomId, int? classSessionId, string? search, string? status, bool allClasses, CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actorUserId)) return Forbid();
        if (!ModelState.IsValid || (classSessionId != null && classRoomId == null)
            || (search?.Trim().Length ?? 0) > 100 || status is not (null or "" or "open" or "done")) return BadRequest();

        var result = await LoadModelAsync(actorUserId, classRoomId, classSessionId, cancellationToken);
        if (!result.Succeeded) return FailureResponse(result);
        result.Data!.Search = (search ?? "").Trim();
        result.Data.Status = status ?? "";
        result.Data.AllClasses = allClasses;

        ViewData["AttendanceSaved"] = TempData["AttendanceSaved"] is true;
        return View(result.Data!);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(AttendanceFormViewModel form, CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actorUserId)) return Forbid();
        if (form.ClassRoomId <= 0 || form.ClassSessionId <= 0) return BadRequest();
        if (!ModelState.IsValid)
            return await RedisplayAsync(actorUserId, form, Array.Empty<AttendanceError>(), 400, true, cancellationToken);

        var request = new SaveAttendanceRequest(form.ClassRoomId, form.ClassSessionId,
            form.Students?.Select(row => row == null ? null! : new SaveAttendanceStudentRequest(row.StudentId, row.Status, row.Note)).ToArray());
        var result = await _attendance.SaveAsync(actorUserId, request, cancellationToken);
        if (result.Succeeded)
        {
            TempData["AttendanceSaved"] = true;
            return RedirectToAction(nameof(Index), new { classRoomId = form.ClassRoomId, classSessionId = form.ClassSessionId,
                search = form.Search, status = form.Status, allClasses = form.AllClasses,
                returnUrl = Url.IsLocalUrl(form.ReturnUrl) ? form.ReturnUrl : null });
        }

        if (result.Code is AttendanceResultCode.Forbidden or AttendanceResultCode.NotFound)
            return FailureResponse(result);

        var preserveSelections = result.Code is AttendanceResultCode.InvalidRequest or AttendanceResultCode.SaveFailed;
        return await RedisplayAsync(actorUserId, form, result.Errors, HttpStatus(result.Code), preserveSelections, cancellationToken);
    }

    private bool TryGetActor(out int actorUserId)
    {
        actorUserId = 0;
        return User.Identity?.IsAuthenticated == true
            && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.None, CultureInfo.InvariantCulture, out actorUserId)
            && actorUserId > 0;
    }

    private async Task<AttendanceResult<AttendanceViewModel>> LoadModelAsync(int actorUserId, int? classRoomId, int? classSessionId, CancellationToken cancellationToken)
    {
        var classes = await _attendance.GetClassesAsync(actorUserId, cancellationToken);
        if (!classes.Succeeded) return CopyFailure<IReadOnlyList<AttendanceClassDto>>(classes);
        var model = new AttendanceViewModel
        {
            ClassRoomId = classRoomId,
            ClassSessionId = classSessionId,
            Classes = classes.Data!.Select(item => new AttendanceClassViewModel
            {
                ClassRoomId = item.ClassRoomId,
                ClassCode = item.ClassCode,
                SubjectName = item.SubjectName
            }).ToList()
        };
        // Trang tổng quan dùng cùng Service phân quyền cho từng lớp; chưa tải danh tính sinh viên.
        var classIds = classRoomId.HasValue ? new[] { classRoomId.Value } : model.Classes.Select(item => item.ClassRoomId).ToArray();
        foreach (var classId in classIds)
        {
            var sessions = await _attendance.GetSessionsAsync(actorUserId, classId, cancellationToken);
            if (!sessions.Succeeded) return CopyFailure<IReadOnlyList<AttendanceSessionDto>>(sessions);
            model.Sessions.AddRange(sessions.Data!.Select(item => new AttendanceSessionViewModel
            {
                ClassSessionId = item.ClassSessionId,
                ClassRoomId = item.ClassRoomId,
                SessionDate = item.SessionDate,
                TimeLabel = item.TimeLabel,
                SlotNumber = item.SlotNumber,
                StartTime = item.StartTime,
                EndTime = item.EndTime,
                Room = item.Room,
                IsOpen = item.IsOpen,
                PresentCount = item.PresentCount,
                AbsentCount = item.AbsentCount,
                LateCount = item.LateCount
            }));
        }
        if (classSessionId == null) return AttendanceResult<AttendanceViewModel>.Success(model);

        var sheet = await _attendance.GetSheetAsync(actorUserId, classRoomId!.Value, classSessionId.Value, cancellationToken);
        if (!sheet.Succeeded) return CopyFailure<AttendanceSheetDto>(sheet);
        model.Students = sheet.Data!.Students.Select(item => new AttendanceStudentViewModel
        {
            StudentId = item.StudentId,
            StudentCode = item.StudentCode,
            FullName = item.FullName,
            Status = item.Status,
            Note = item.Note
        }).ToList();
        return AttendanceResult<AttendanceViewModel>.Success(model);
    }

    private async Task<IActionResult> RedisplayAsync(int actorUserId, AttendanceFormViewModel form,
        IReadOnlyList<AttendanceError> errors, int statusCode, bool preserveSelections, CancellationToken cancellationToken)
    {
        // Nạp lại danh tính và quyền qua Service; không dùng họ tên/mã sinh viên từ form.
        var loaded = await LoadModelAsync(actorUserId, form.ClassRoomId, form.ClassSessionId, cancellationToken);
        if (!loaded.Succeeded) return FailureResponse(loaded);
        var model = loaded.Data!;
        model.Search = (form.Search ?? "").Trim();
        model.Status = form.Status ?? "";
        model.AllClasses = form.AllClasses;
        var restored = preserveSelections && RestoreSubmittedRows(model, form);
        if (!restored)
        {
            var messages = ModelState.Values.SelectMany(value => value.Errors)
                .Select(error => string.IsNullOrEmpty(error.ErrorMessage) ? "Dữ liệu gửi lên không hợp lệ." : error.ErrorMessage).ToArray();
            ModelState.Clear();
            foreach (var message in messages) ModelState.AddModelError("", message);
            ModelState.AddModelError("", "Đã nạp lại dữ liệu hiện tại. Hãy kiểm tra danh sách và trạng thái trước khi lưu tiếp.");
        }

        foreach (var error in errors)
        {
            var key = restored && error.RowIndex is int index && index >= 0 && index < model.Students.Count
                && error.Field is "StudentId" or "Status" or "Note" ? $"Students[{error.RowIndex}].{error.Field}" : "";
            ModelState.AddModelError(key, error.Message);
        }
        if (ModelState.IsValid) ModelState.AddModelError("", "Không thể lưu điểm danh. Vui lòng kiểm tra lại dữ liệu.");
        var view = View("Index", model);
        view.StatusCode = statusCode;
        return view;
    }

    private static bool RestoreSubmittedRows(AttendanceViewModel model, AttendanceFormViewModel form)
    {
        var trusted = model.Students.ToDictionary(student => student.StudentId);
        var rows = form.Students;
        if (rows == null || rows.Count != trusted.Count || rows.Any(row => row == null || !trusted.ContainsKey(row.StudentId))
            || rows.Select(row => row.StudentId).Distinct().Count() != trusted.Count) return false;

        // Giữ thứ tự gửi để ModelState Students[i] trỏ đúng người; danh tính vẫn lấy từ Service.
        model.Students = rows.Select(row => new AttendanceStudentViewModel
        {
            StudentId = row.StudentId,
            StudentCode = trusted[row.StudentId].StudentCode,
            FullName = trusted[row.StudentId].FullName,
            Status = row.Status,
            Note = row.Note
        }).ToList();
        return true;
    }

    private IActionResult FailureResponse<T>(AttendanceResult<T> result)
        => result.Code == AttendanceResultCode.Forbidden ? Forbid()
            : Problem(statusCode: HttpStatus(result.Code), title: result.Errors.FirstOrDefault()?.Message ?? "Không thể xử lý điểm danh.");

    private static int HttpStatus(AttendanceResultCode code) => code switch
    {
        AttendanceResultCode.Forbidden => 403,
        AttendanceResultCode.NotFound => 404,
        AttendanceResultCode.InvalidRequest => 400,
        AttendanceResultCode.RosterChanged or AttendanceResultCode.DataConflict or AttendanceResultCode.SessionNotStarted => 409,
        AttendanceResultCode.DataUnavailable or AttendanceResultCode.SaveFailed => 503,
        _ => 500
    };

    private static AttendanceResult<AttendanceViewModel> CopyFailure<T>(AttendanceResult<T> source)
        => AttendanceResult<AttendanceViewModel>.Failure(source.Code, source.Errors.ToArray());
}
