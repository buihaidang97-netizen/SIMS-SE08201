using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using SIMS.Models;

namespace SIMS.Controllers;

/// <summary>Phần dùng chung của các controller bài tập/chấm điểm/học liệu: lấy người dùng, đổi file upload, banner kết quả.</summary>
public abstract class CourseworkControllerBase : Controller
{
    protected bool TryGetActor(out int actorId) =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out actorId) && actorId > 0;

    protected string ActorRole => User.FindFirstValue(ClaimTypes.Role) ?? "";

    /// <summary>Gọi action với file upload (nếu có); stream được đóng sau khi service xử lý xong.</summary>
    protected static async Task<T> WithUploadAsync<T>(IFormFile? file, Func<UploadedFile?, Task<T>> action)
    {
        if (file == null || file.Length == 0) return await action(null);
        await using var stream = file.OpenReadStream();
        return await action(new UploadedFile(Path.GetFileName(file.FileName), file.Length, stream));
    }

    /// <summary>Như WithUploadAsync nhưng cho nhiều file (vd các trang bài đã vẽ chấm); đóng mọi stream sau khi xong.</summary>
    protected static async Task<T> WithUploadsAsync<T>(IReadOnlyList<IFormFile>? files, Func<IReadOnlyList<UploadedFile>, Task<T>> action)
    {
        var streams = new List<Stream>();
        try
        {
            var uploads = new List<UploadedFile>();
            foreach (var file in files ?? [])
            {
                if (file.Length == 0) continue;
                var stream = file.OpenReadStream();
                streams.Add(stream);
                uploads.Add(new UploadedFile(Path.GetFileName(file.FileName), file.Length, stream));
            }
            return await action(uploads);
        }
        finally
        {
            foreach (var stream in streams) await stream.DisposeAsync();
        }
    }

    /// <summary>Đặt banner Success/Error theo kết quả service.</summary>
    protected void Flash(CourseworkResult result)
    {
        if (result.Succeeded)
        {
            TempData[result.IsWarning ? "Warning" : "Success"] = result.Message ?? "Đã lưu.";
        }
        else
        {
            TempData["Error"] = result.Message ?? "Không thực hiện được thao tác.";
        }
    }

    /// <summary>Trả file để tải; file đã mất trên máy chủ thì báo lỗi và quay lại trang trước.</summary>
    protected IActionResult FileOrBack(StoredFile? file, string fallbackAction, object? routeValues = null)
    {
        if (file != null) return File(file.Content, file.ContentType, file.DownloadName);
        TempData["Error"] = "Không tìm thấy file hoặc bạn không có quyền tải file này.";
        return RedirectToAction(fallbackAction, routeValues);
    }

    protected IActionResult Failure(CourseworkResult result) => result.Code switch
    {
        CourseworkResultCode.NotFound => NotFound(),
        CourseworkResultCode.Forbidden => Forbid(),
        _ => BadRequest()
    };
}
