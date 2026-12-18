using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using SIMS.Models;

namespace SIMS.Controllers;

// ============================================================================
// [LỚP CHA DÙNG CHUNG cho các controller của module Bài tập]
// Được kế thừa bởi: AssignmentController, SubmissionController, GradingController, MaterialController.
// Mục đích: gom code lặp lại vào 1 chỗ (nguyên tắc DRY):
//   - TryGetActor   : lấy Id người đang đăng nhập
//   - ActorRole     : lấy vai trò (ADMIN/TEACHER/STUDENT)
//   - WithUploadAsync / WithUploadsAsync : xử lý file upload (1 file / nhiều file) và đóng stream an toàn
//   - Flash         : hiện banner thông báo xanh/vàng/đỏ sau khi thao tác
//   - FileOrBack    : trả file để tải hoặc báo lỗi
//   - Failure       : đổi mã lỗi nghiệp vụ -> HTTP 404/403/400
// "abstract" = không tạo đối tượng trực tiếp, chỉ để kế thừa.
// ============================================================================

/// <summary>Phần dùng chung của các controller bài tập/chấm điểm/học liệu: lấy người dùng, đổi file upload, banner kết quả.</summary>
public abstract class CourseworkControllerBase : Controller
{
    // Đọc claim NameIdentifier (Id user, được ghi vào cookie lúc đăng nhập) -> chuyển sang int.
    // Trả false nếu chưa đăng nhập/claim sai -> controller sẽ trả Forbid().
    protected bool TryGetActor(out int actorId) =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out actorId) && actorId > 0;

    // Vai trò của người đăng nhập (dùng khi service cần phân biệt Admin/GV/SV, vd tải file đề).
    protected string ActorRole => User.FindFirstValue(ClaimTypes.Role) ?? "";

    /// <summary>Gọi action với file upload (nếu có); stream được đóng sau khi service xử lý xong.</summary>
    // Đổi IFormFile (kiểu của ASP.NET) -> UploadedFile (kiểu của mình) để Service không phụ thuộc vào web framework.
    protected static async Task<T> WithUploadAsync<T>(IFormFile? file, Func<UploadedFile?, Task<T>> action)
    {
        // Không chọn file hoặc file rỗng -> gọi service với null (vd bài tự luận không có file đề).
        if (file == null || file.Length == 0) return await action(null);
        // "await using": stream tự đóng khi ra khỏi hàm, kể cả khi có exception -> không rò rỉ tài nguyên.
        await using var stream = file.OpenReadStream();
        // Path.GetFileName: chỉ lấy tên file, bỏ phần đường dẫn trình duyệt gửi kèm (chống path traversal).
        return await action(new UploadedFile(Path.GetFileName(file.FileName), file.Length, stream));
    }

    /// <summary>Như WithUploadAsync nhưng cho nhiều file (vd các trang bài đã vẽ chấm); đóng mọi stream sau khi xong.</summary>
    // Dùng ở GradingController.Grade: mỗi trang PDF đã vẽ chấm được gửi lên dưới dạng 1 ảnh JPEG.
    protected static async Task<T> WithUploadsAsync<T>(IReadOnlyList<IFormFile>? files, Func<IReadOnlyList<UploadedFile>, Task<T>> action)
    {
        var streams = new List<Stream>();
        try
        {
            var uploads = new List<UploadedFile>();
            foreach (var file in files ?? [])
            {
                // Bỏ qua file rỗng.
                if (file.Length == 0) continue;
                var stream = file.OpenReadStream();
                // Ghi nhớ stream để đóng ở finally.
                streams.Add(stream);
                uploads.Add(new UploadedFile(Path.GetFileName(file.FileName), file.Length, stream));
            }
            return await action(uploads);
        }
        finally
        {
            // Luôn đóng hết stream dù thành công hay lỗi.
            foreach (var stream in streams) await stream.DisposeAsync();
        }
    }

    /// <summary>Đặt banner Success/Error theo kết quả service.</summary>
    // TempData sống qua 1 lần redirect -> _Layout.cshtml đọc TempData["Success"/"Warning"/"Error"] để hiện banner.
    protected void Flash(CourseworkResult result)
    {
        if (result.Succeeded)
        {
            // Thành công nhưng có cảnh báo (vd lưu bài OK nhưng gửi thông báo cho SV lỗi) -> banner vàng "Warning".
            TempData[result.IsWarning ? "Warning" : "Success"] = result.Message ?? "Đã lưu.";
        }
        else
        {
            // Thất bại -> banner đỏ.
            TempData["Error"] = result.Message ?? "Không thực hiện được thao tác.";
        }
    }

    /// <summary>Trả file để tải; file đã mất trên máy chủ thì báo lỗi và quay lại trang trước.</summary>
    // StoredFile = nội dung + ContentType + tên tải về; service trả null nếu không có quyền hoặc file không tồn tại.
    protected IActionResult FileOrBack(StoredFile? file, string fallbackAction, object? routeValues = null)
    {
        if (file != null) return File(file.Content, file.ContentType, file.DownloadName);
        TempData["Error"] = "Không tìm thấy file hoặc bạn không có quyền tải file này.";
        return RedirectToAction(fallbackAction, routeValues);
    }

    // Đổi mã kết quả nghiệp vụ (CourseworkResultCode) sang HTTP status code.
    protected IActionResult Failure(CourseworkResult result) => result.Code switch
    {
        // NotFound -> HTTP 404, Forbidden -> HTTP 403, còn lại -> HTTP 400.
        CourseworkResultCode.NotFound => NotFound(),
        CourseworkResultCode.Forbidden => Forbid(),
        _ => BadRequest()
    };
}
