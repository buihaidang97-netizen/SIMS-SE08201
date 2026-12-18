// dùng thư viện phân quyền ([Authorize])
using Microsoft.AspNetCore.Authorization;
// dùng thư viện MVC (Controller, IActionResult, [HttpGet], [HttpPost])
using Microsoft.AspNetCore.Mvc;
// dùng các interface (IGradingService)
using SIMS.Interfaces;
// dùng các model (GradeFormViewModel, CourseworkResultCode)
using SIMS.Models;
// dùng các entity (Roles - tên vai trò)
using SIMS.SimsDB.Entities;

// khai báo namespace của các controller phía giảng viên
namespace SIMS.Controllers.Teacher;

// ============================================================================
// [CONTROLLER CHẤM ĐIỂM - phía GIẢNG VIÊN]  URL gốc: /Grading
// Tính năng trong file này:
//   1. Index      (GET  /Grading/Index/{assignmentId})   -> Bảng chấm: sĩ số, đã nộp/chưa nộp/chờ chấm, lọc + tìm
//   2. Submission (GET  /Grading/Submission/{submissionId}) -> Trang chấm 1 bài: xem PDF + VẼ CHẤM lên bài
//   3. Grade      (POST /Grading/Grade)                  -> Lưu điểm + nhận xét (+ các trang đã vẽ chấm)
//   4. Publish    (POST /Grading/Publish/{assignmentId}) -> CÔNG BỐ ĐIỂM cho SV thấy
//   5. GradedFile (GET  /Grading/GradedFile/{id})        -> Tải bản PDF đã vẽ chấm
//   6. File       (GET  /Grading/File/{id})              -> Tải file bài gốc SV nộp
// Nghiệp vụ: GradingService (SIMS/Services/GradingService.cs) -> dùng Strategy pattern (EssayGrader/QuizGrader).
// View: SIMS/Views/Grading/Index.cshtml, Submission.cshtml; JS vẽ chấm: wwwroot/js/grading-canvas.js
// ============================================================================

/// <summary>Bảng chấm bài của giảng viên phụ trách lớp: xem bài nộp, nhập điểm/nhận xét, công bố điểm.</summary>
// Chỉ TEACHER được chấm (Admin không chấm). Service còn kiểm tra GV phải phụ trách đúng lớp đó.
[Authorize(Roles = Roles.Teacher)]
// kế thừa lớp cha CourseworkControllerBase để dùng chung TryGetActor, Flash, FileOrBack, WithUploadsAsync
public class GradingController : CourseworkControllerBase
{
    // service xử lý nghiệp vụ chấm điểm (readonly: chỉ gán 1 lần trong constructor)
    private readonly IGradingService _grading;

    // Constructor Injection: ASP.NET tự truyền GradingService vào (đăng ký trong Program.cs)
    public GradingController(IGradingService grading)
    {
        // lưu service vào biến để các hàm bên dưới dùng
        _grading = grading;
    }

    // ---------------- [1] BẢNG CHẤM BÀI CỦA 1 BÀI TẬP ----------------
    // GET /Grading/Index/{id}?filter=all|submitted|missing|wait&search=tên/mã SV/email
    [HttpGet]
    // id = mã bài tập; filter = lọc theo trạng thái nộp; search = từ khóa tìm sinh viên
    public async Task<IActionResult> Index(int id, string? filter, string? search)
    {
        // lấy id giảng viên đang đăng nhập, không có thì chặn truy cập (HTTP 403)
        if (!TryGetActor(out var actorId)) return Forbid();
        // null khi bài không tồn tại hoặc GV không dạy lớp đó -> 404.
        var model = await _grading.GetBoardAsync(actorId, id, filter, search);
        // không có dữ liệu thì trả 404, có thì hiển thị Views/Grading/Index.cshtml
        return model == null ? NotFound() : View(model);
    }

    // ---------------- [2] TRANG CHẤM 1 BÀI NỘP ----------------
    // GET /Grading/Submission/{id}  (id = SubmissionId)
    [HttpGet]
    // id = mã bài nộp của sinh viên
    public async Task<IActionResult> Submission(int id)
    {
        // lấy id giảng viên đang đăng nhập, không có thì chặn truy cập
        if (!TryGetActor(out var actorId)) return Forbid();
        // Model có: thông tin SV, link file PDF, điểm/nhận xét cũ, Id bài trước/bài tiếp (nút "SV trước/tiếp").
        var model = await _grading.GetSubmissionAsync(actorId, id);
        // không tìm thấy bài nộp (hoặc không có quyền) thì trả 404, có thì hiển thị Views/Grading/Submission.cshtml
        return model == null ? NotFound() : View(model);
    }

    // ---------------- [3] LƯU ĐIỂM + NHẬN XÉT (+ BẢN VẼ CHẤM) ----------------
    // POST /Grading/Grade
    // Các trang vẽ chấm gửi kèm dạng ảnh JPEG nên cho phép request lớn hơn mặc định.
    // Giới hạn 64MB cho cả request và phần multipart (mặc định ASP.NET chỉ ~28MB).
    // ValidateAntiForgeryToken: chống giả mạo form (CSRF)
    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(64 * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 64 * 1024 * 1024)]
    // form = điểm, nhận xét, mã bài nộp; annotatedPages = các ảnh trang đã vẽ chấm
    public async Task<IActionResult> Grade(GradeFormViewModel form, List<IFormFile>? annotatedPages)
    {
        // lấy id giảng viên đang đăng nhập, không có thì chặn truy cập
        if (!TryGetActor(out var actorId)) return Forbid();
        // mã bài nộp không hợp lệ thì trả lỗi HTTP 400
        if (form.SubmissionId <= 0) return BadRequest();
        // Validate GradeFormViewModel (điểm bắt buộc, nhận xét <= độ dài cho phép...).
        if (!ModelState.IsValid)
        {
            // gom tất cả câu báo lỗi lại thành 1 dòng để hiện banner đỏ
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
            // quay lại trang chấm của bài nộp đó
            return RedirectToAction(nameof(Submission), new { id = form.SubmissionId });
        }

        // annotatedPages: các trang PDF đã vẽ (mỗi trang 1 ảnh JPEG, do grading-canvas.js tạo ra).
        // Service: kiểm tra điểm 0..MaxScore bằng EssayGrader, ghép ảnh thành PDF (AnnotatedPdfBuilder), lưu điểm.
        // RemoveAnnotation = true: GV tick "Gỡ bản đã vẽ chấm".
        var result = await WithUploadsAsync(annotatedPages, pages =>
            // gọi service chấm bài: lưu điểm, nhận xét và bản vẽ chấm
            _grading.GradeAsync(actorId, form.SubmissionId, form.Score, form.Feedback, pages, form.RemoveAnnotation));
        // không tìm thấy bài nộp hoặc không có quyền thì trả 404/403
        if (result.Code is CourseworkResultCode.NotFound or CourseworkResultCode.Forbidden) return Failure(result);
        // hiện banner kết quả (xanh: thành công, đỏ: lỗi như điểm ngoài thang)
        Flash(result);
        // quay lại trang chấm để giảng viên thấy điểm vừa lưu
        return RedirectToAction(nameof(Submission), new { id = form.SubmissionId });
    }

    // ---------------- [4] CÔNG BỐ ĐIỂM ----------------
    // POST /Grading/Publish/{id}  (id = AssignmentId)
    // Ghi Assignment.GradesPublishedAt = thời điểm hiện tại -> từ đó SV mới thấy điểm bài TỰ LUẬN.
    [HttpPost, ValidateAntiForgeryToken]
    // id = mã bài tập cần công bố điểm
    public async Task<IActionResult> Publish(int id)
    {
        // lấy id giảng viên đang đăng nhập, không có thì chặn truy cập
        if (!TryGetActor(out var actorId)) return Forbid();
        // gọi service công bố điểm cả lớp
        var result = await _grading.PublishAsync(actorId, id);
        // không tìm thấy bài tập thì trả 404
        if (result.Code == CourseworkResultCode.NotFound) return NotFound();
        // hiện banner kết quả
        Flash(result);
        // quay lại bảng chấm của bài tập đó
        return RedirectToAction(nameof(Index), new { id });
    }

    // ---------------- [5] TẢI BẢN ĐÃ VẼ CHẤM ----------------
    [HttpGet]
    // id = mã bài nộp
    public async Task<IActionResult> GradedFile(int id)
    {
        // lấy id giảng viên đang đăng nhập, không có thì chặn truy cập
        if (!TryGetActor(out var actorId)) return Forbid();
        // có file thì trả về để tải, không có (hoặc không có quyền) thì báo lỗi và quay lại trang chấm
        return FileOrBack(await _grading.OpenGradedFileAsync(actorId, id), nameof(Submission), new { id });
    }

    // ---------------- [6] TẢI FILE GỐC SV NỘP ----------------
    // Trang chấm dùng URL này để pdf.js tải PDF và hiển thị trên canvas.
    [HttpGet]
    // id = mã bài nộp
    public async Task<IActionResult> File(int id)
    {
        // lấy id giảng viên đang đăng nhập, không có thì chặn truy cập
        if (!TryGetActor(out var actorId)) return Forbid();
        // có file thì trả về để tải, không có (hoặc không có quyền) thì báo lỗi và quay lại trang chấm
        return FileOrBack(await _grading.OpenSubmissionFileAsync(actorId, id), nameof(Submission), new { id });
    }
}
