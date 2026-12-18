// dùng thư viện phân quyền
using Microsoft.AspNetCore.Authorization;
// dùng thư viện MVC (controller, action)
using Microsoft.AspNetCore.Mvc;
// dùng các interface service
using SIMS.Interfaces;
// dùng các model, view model
using SIMS.Models;
// dùng các entity (Roles)
using SIMS.SimsDB.Entities;

// khai báo namespace controller của giảng viên
namespace SIMS.Controllers.Teacher;

// chỉ admin và giảng viên được vào trang bài tập
[Authorize(Roles = Roles.Admin + "," + Roles.Teacher)]
// controller quản lý bài tập (giao, sửa, xóa, xem bài tập)
public class AssignmentController : CourseworkControllerBase
{
    // service xử lý nghiệp vụ bài tập
    private readonly IAssignmentService _assignments;

    // hàm khởi tạo nhận service bài tập
    public AssignmentController(IAssignmentService assignments)
    {
        // lưu service bài tập để dùng trong các action
        _assignments = assignments;
    }

    // mở trang danh sách bài tập
    [HttpGet]
    // hiển thị danh sách bài tập có lọc theo tên, lớp, loại
    public async Task<IActionResult> Index([FromQuery] AssignmentFilter filter)
    {
        // lấy id người đăng nhập, không có thì chặn truy cập
        if (!TryGetActor(out var actorId)) return Forbid();
        // lấy danh sách bài tập và hiển thị ra trang
        return View(await _assignments.GetIndexAsync(actorId, User.IsInRole(Roles.Admin), filter));
    }

    // mở trang chi tiết bài tập
    [HttpGet]
    // hiển thị chi tiết một bài tập
    public async Task<IActionResult> Details(int id)
    {
        // lấy id người đăng nhập, không có thì chặn truy cập
        if (!TryGetActor(out var actorId)) return Forbid();
        // lấy thông tin chi tiết bài tập
        var model = await _assignments.GetDetailsAsync(actorId, User.IsInRole(Roles.Admin), id);
        // không tìm thấy thì báo 404, có thì hiển thị trang chi tiết
        return model == null ? NotFound() : View(model);
    }

    // mở form tạo bài tập, chỉ giảng viên
    [HttpGet, Authorize(Roles = Roles.Teacher)]
    // hiển thị form tạo bài tập mới
    public async Task<IActionResult> Create(int? classId)
    {
        // lấy id người đăng nhập, không có thì chặn truy cập
        if (!TryGetActor(out var actorId)) return Forbid();
        // tạo dữ liệu mặc định cho form
        var model = new AssignmentFormViewModel
        {
            // chọn sẵn lớp nếu được truyền vào
            ClassId = classId ?? 0,
            // hạn nộp mặc định là 7 ngày sau lúc 23:59
            Deadline = DateTime.Today.AddDays(7).AddHours(23).AddMinutes(59),
            // lấy danh sách lớp giảng viên đang dạy cho ô chọn lớp
            Classes = await _assignments.GetTeacherClassesAsync(actorId)
        };
        // hiển thị form tạo bài tập
        return View("Form", model);
    }

    // nhận form tạo bài tập, chỉ giảng viên, có chống giả mạo form
    [HttpPost, Authorize(Roles = Roles.Teacher), ValidateAntiForgeryToken]
    // giới hạn dung lượng gửi lên 12MB (file đề)
    [RequestSizeLimit(12 * 1024 * 1024)]
    // lưu bài tập mới
    public async Task<IActionResult> Create(AssignmentFormViewModel form, CancellationToken cancellationToken)
    {
        // lấy id người đăng nhập, không có thì chặn truy cập
        if (!TryGetActor(out var actorId)) return Forbid();
        // bài mới thì không có id
        form.AssignmentId = null;
        // dữ liệu nhập sai thì hiển thị lại form kèm lỗi
        if (!ModelState.IsValid) return await Redisplay(actorId, form);

        // lưu file đề (nếu có) và tạo bài tập
        var result = await WithUploadAsync(form.Attachment,
            // gọi service tạo bài tập
            file => _assignments.CreateAsync(actorId, form.ToRequest(), file, cancellationToken));
        // tạo bài tập không thành công
        if (!result.Succeeded)
        {
            // không có quyền với lớp này thì chặn truy cập
            if (result.Code == CourseworkResultCode.Forbidden) return Forbid();
            // hiển thị thông báo lỗi trên form
            ModelState.AddModelError("", result.Message ?? "Không lưu được bài tập.");
            // hiển thị lại form để sửa
            return await Redisplay(actorId, form);
        }

        // hiển thị thông báo tạo bài tập thành công
        Flash(result);
        // chuyển sang trang chi tiết bài tập vừa tạo
        return RedirectToAction(nameof(Details), new { id = result.Id });
    }

    // mở form sửa bài tập, chỉ giảng viên
    [HttpGet, Authorize(Roles = Roles.Teacher)]
    // hiển thị form sửa bài tập
    public async Task<IActionResult> Edit(int id)
    {
        // lấy id người đăng nhập, không có thì chặn truy cập
        if (!TryGetActor(out var actorId)) return Forbid();
        // lấy dữ liệu bài tập cũ đổ vào form
        var model = await _assignments.GetEditFormAsync(actorId, id);
        // không tìm thấy thì báo 404, có thì hiển thị form sửa
        return model == null ? NotFound() : View("Form", model);
    }

    // nhận form sửa bài tập, chỉ giảng viên, có chống giả mạo form
    [HttpPost, Authorize(Roles = Roles.Teacher), ValidateAntiForgeryToken]
    // giới hạn dung lượng gửi lên 12MB (file đề)
    [RequestSizeLimit(12 * 1024 * 1024)]
    // lưu thay đổi bài tập
    public async Task<IActionResult> Edit(int id, AssignmentFormViewModel form)
    {
        // lấy id người đăng nhập, không có thì chặn truy cập
        if (!TryGetActor(out var actorId)) return Forbid();
        // lấy id bài tập từ đường dẫn
        form.AssignmentId = id;
        // dữ liệu nhập sai thì hiển thị lại form kèm lỗi
        if (!ModelState.IsValid) return await Redisplay(actorId, form);

        // lưu file đề mới (nếu có) và cập nhật bài tập
        var result = await WithUploadAsync(form.Attachment, file => _assignments.UpdateAsync(actorId, form.ToRequest(), file));
        // cập nhật bài tập không thành công
        if (!result.Succeeded)
        {
            // không có quyền hoặc không tìm thấy bài thì báo lỗi 403/404
            if (result.Code is CourseworkResultCode.Forbidden or CourseworkResultCode.NotFound) return Failure(result);
            // hiển thị thông báo lỗi trên form
            ModelState.AddModelError("", result.Message ?? "Không lưu được bài tập.");
            // hiển thị lại form để sửa
            return await Redisplay(actorId, form);
        }

        // hiển thị thông báo sửa bài tập thành công
        Flash(result);
        // chuyển sang trang chi tiết bài tập
        return RedirectToAction(nameof(Details), new { id });
    }

    // nhận yêu cầu xóa bài tập, chỉ giảng viên, có chống giả mạo form
    [HttpPost, Authorize(Roles = Roles.Teacher), ValidateAntiForgeryToken]
    // xóa bài tập
    public async Task<IActionResult> Delete(int id)
    {
        // lấy id người đăng nhập, không có thì chặn truy cập
        if (!TryGetActor(out var actorId)) return Forbid();
        // gọi service xóa bài tập
        var result = await _assignments.DeleteAsync(actorId, id);
        // không tìm thấy hoặc không có quyền thì báo lỗi 404/403
        if (result.Code is CourseworkResultCode.NotFound or CourseworkResultCode.Forbidden) return Failure(result);
        // hiển thị thông báo kết quả xóa
        Flash(result);
        // xóa được thì về danh sách, không xóa được thì về trang chi tiết
        return result.Succeeded ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Details), new { id });
    }

    // mở đường dẫn tải file đề
    [HttpGet]
    // tải file đề bài tập
    public async Task<IActionResult> Attachment(int id)
    {
        // lấy id người đăng nhập, không có thì chặn truy cập
        if (!TryGetActor(out var actorId)) return Forbid();
        // có file thì tải về, không có thì báo lỗi và quay lại trang chi tiết
        return FileOrBack(await _assignments.OpenAttachmentAsync(actorId, ActorRole, id), nameof(Details), new { id });
    }

    // hiển thị lại form khi nhập lỗi
    private async Task<IActionResult> Redisplay(int teacherId, AssignmentFormViewModel form)
    {
        // nạp lại danh sách lớp cho ô chọn lớp
        form.Classes = await _assignments.GetTeacherClassesAsync(teacherId);
        // đang sửa bài tập (có id)
        if (form.AssignmentId is { } id)
        {
            // lấy lại dữ liệu bài tập hiện tại
            var current = await _assignments.GetEditFormAsync(teacherId, id);
            // không tìm thấy bài thì báo 404
            if (current == null) return NotFound();
            // giữ trạng thái đã có bài nộp (để khóa các ô không được sửa)
            form.HasSubmissions = current.HasSubmissions;
            // giữ tên file đề hiện tại
            form.CurrentAttachmentName = current.CurrentAttachmentName;
        }
        // hiển thị lại form
        return View("Form", form);
    }
}
