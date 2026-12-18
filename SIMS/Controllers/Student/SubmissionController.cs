using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers.Student;

// ============================================================================
// [CONTROLLER NỘP BÀI - phía SINH VIÊN]  URL gốc: /Submission
// Tính năng trong file này:
//   1. Index       (GET  /Submission)                -> Danh sách bài tập của các lớp SV đang học
//   2. Details     (GET  /Submission/Details/5)      -> Xem đề + trạng thái nộp + điểm/nhận xét
//   3. SubmitEssay (POST /Submission/SubmitEssay)    -> Nộp bài TỰ LUẬN (file PDF <= 5MB + ghi chú)
//   4. Quiz        (GET  /Submission/Quiz/5)         -> Mở trang làm QUIZ
//   5. SubmitQuiz  (POST /Submission/SubmitQuiz)     -> Nộp quiz, hệ thống CHẤM NGAY (QuizGrader)
//   6. Grades      (GET  /Submission/Grades)         -> Bảng điểm của SV theo lớp, điểm TB thang 10
//   7. Attachment  (GET  /Submission/Attachment/5)   -> Tải file đề bài
//   8. GradedFile  (GET  /Submission/GradedFile/5)   -> Tải bài đã được GV vẽ chấm (sau khi công bố điểm)
//   9. File        (GET  /Submission/File/5)         -> Tải lại file bài mình đã nộp
// Nghiệp vụ nằm ở SubmissionService (SIMS/Services/SubmissionService.cs).
// View: SIMS/Views/Submission/Index.cshtml, Details.cshtml, Quiz.cshtml, Grades.cshtml
// ============================================================================

/// <summary>Sinh viên xem bài tập, nộp tự luận (PDF), làm quiz và xem bảng điểm của mình.</summary>
// Chỉ vai trò STUDENT được vào controller này.
[Authorize(Roles = Roles.Student)]
public class SubmissionController : CourseworkControllerBase
{
    // Service nộp bài/làm quiz/xem điểm.
    private readonly ISubmissionService _submissions;
    // Dùng lại AssignmentService chỉ để mở file đề bài (DRY: không viết lại logic kiểm tra quyền tải đề).
    private readonly IAssignmentService _assignments;

    // Constructor Injection (DI).
    public SubmissionController(ISubmissionService submissions, IAssignmentService assignments)
    {
        _submissions = submissions;
        _assignments = assignments;
    }

    // ---------------- [1] DANH SÁCH BÀI TẬP CỦA SV ----------------
    // GET /Submission?Search=...&ClassId=...&Type=...  -> tìm theo tên bài/môn, lọc theo lớp, lọc loại bài (Essay/Quiz).
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] StudentAssignmentFilter filter)
    {
        // Id SV lấy từ cookie đăng nhập, KHÔNG lấy từ URL -> SV không xem được bài của người khác.
        if (!TryGetActor(out var studentId)) return Forbid();
        return View(await _submissions.GetAssignmentsAsync(studentId, filter));
    }

    // ---------------- [2] CHI TIẾT BÀI TẬP (phía SV) ----------------
    // GET /Submission/Details/{id}  (id = AssignmentId)
    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        if (!TryGetActor(out var studentId)) return Forbid();
        // null khi bài không thuộc lớp SV đang học (Enrollment Active) -> 404.
        var model = await _submissions.GetDetailAsync(studentId, id);
        return model == null ? NotFound() : View(model);
    }

    // ---------------- [3] NỘP BÀI TỰ LUẬN (PDF) ----------------
    // POST /Submission/SubmitEssay
    // RequestSizeLimit 6MB: chặn từ tầng web request quá lớn (file PDF tối đa 5MB + phần form).
    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> SubmitEssay(EssaySubmitViewModel form)
    {
        if (!TryGetActor(out var studentId)) return Forbid();
        if (form.AssignmentId <= 0) return BadRequest();
        // Lỗi validate (ghi chú > 2000 ký tự...) -> gom thông báo lỗi lên banner đỏ rồi quay lại trang chi tiết.
        if (!ModelState.IsValid)
        {
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
            return RedirectToAction(nameof(Details), new { id = form.AssignmentId });
        }

        // Service kiểm tra: đúng lớp, còn hạn, chưa bị chấm, đúng PDF (đuôi .pdf + 5 byte đầu "%PDF-"), <= 5MB.
        // Nộp lại trước hạn thì thay file cũ.
        var result = await WithUploadAsync(form.File, file => _submissions.SubmitEssayAsync(studentId, form.AssignmentId, file, form.Note));
        if (result.Code == CourseworkResultCode.NotFound) return NotFound();
        Flash(result);
        return RedirectToAction(nameof(Details), new { id = form.AssignmentId });
    }

    // ---------------- [4] MỞ TRANG LÀM QUIZ ----------------
    // GET /Submission/Quiz/{id}
    [HttpGet]
    public async Task<IActionResult> Quiz(int id)
    {
        if (!TryGetActor(out var studentId)) return Forbid();
        // Trả về tuple (kết quả, đề quiz). Đề quiz KHÔNG chứa đáp án đúng (không lộ đáp án ra HTML).
        var (result, quiz) = await _submissions.GetQuizAsync(studentId, id);
        if (result.Code == CourseworkResultCode.NotFound) return NotFound();
        // quiz == null: đã nộp rồi / hết hạn / không phải quiz -> báo lỗi, quay về trang chi tiết.
        if (quiz == null)
        {
            Flash(result);
            return RedirectToAction(nameof(Details), new { id });
        }
        return View(quiz);
    }

    // ---------------- [5] NỘP QUIZ - CHẤM TỰ ĐỘNG ----------------
    // POST /Submission/SubmitQuiz
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitQuiz(QuizSubmitViewModel form)
    {
        if (!TryGetActor(out var studentId)) return Forbid();
        if (form.AssignmentId <= 0) return BadRequest();

        // form.Answers: Dictionary<QuestionId, đáp án SV chọn/nhập>.
        // Service: chỉ nộp 1 lần, trước hạn; chấm ngay bằng QuizGrader (Strategy pattern), lưu SubmissionDetails + điểm.
        var result = await _submissions.SubmitQuizAsync(studentId, form.AssignmentId, form.Answers);
        if (result.Code == CourseworkResultCode.NotFound) return NotFound();
        Flash(result);
        return RedirectToAction(nameof(Details), new { id = form.AssignmentId });
    }

    // ---------------- [6] BẢNG ĐIỂM CỦA SINH VIÊN ----------------
    // GET /Submission/Grades?classId=...&search=...
    [HttpGet]
    public async Task<IActionResult> Grades(int? classId, string? search)
    {
        if (!TryGetActor(out var studentId)) return Forbid();
        // Điểm nhóm theo lớp, điểm TB quy về thang 10; bài tự luận chỉ hiện điểm khi GV đã "Công bố điểm".
        return View(await _submissions.GetGradesAsync(studentId, classId, search));
    }

    // ---------------- [7] TẢI FILE ĐỀ BÀI (SV) ----------------
    /// <summary>File đề bài của lớp sinh viên đang học.</summary>
    [HttpGet]
    public async Task<IActionResult> Attachment(int id)
    {
        if (!TryGetActor(out var studentId)) return Forbid();
        // Truyền vai trò Student -> service kiểm tra SV có đang học lớp đó (Enrollment Active) không.
        return FileOrBack(await _assignments.OpenAttachmentAsync(studentId, Roles.Student, id), nameof(Details), new { id });
    }

    // ---------------- [8] TẢI BÀI ĐÃ ĐƯỢC GV VẼ CHẤM ----------------
    /// <summary>Bài làm có nét chấm của giảng viên (sau khi công bố điểm).</summary>
    [HttpGet]
    public async Task<IActionResult> GradedFile(int id)
    {
        if (!TryGetActor(out var studentId)) return Forbid();
        // Service chỉ trả file khi điểm đã được công bố (GradesPublishedAt != null).
        return FileOrBack(await _submissions.OpenGradedFileAsync(studentId, id), nameof(Details), new { id });
    }

    // ---------------- [9] TẢI LẠI FILE BÀI MÌNH ĐÃ NỘP ----------------
    [HttpGet]
    public async Task<IActionResult> File(int id)
    {
        if (!TryGetActor(out var studentId)) return Forbid();
        // Chỉ mở được bài nộp của CHÍNH SV đang đăng nhập.
        return FileOrBack(await _submissions.OpenOwnFileAsync(studentId, id), nameof(Details), new { id });
    }
}
