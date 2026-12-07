using SIMS.Models;

namespace SIMS.Interfaces;

public interface IEnrollmentService
{
    /// <summary>Dữ liệu khối "Xếp sinh viên vào lớp". <paramref name="majorFilter"/>: null = ngành của lớp, 0 = tất cả ngành.</summary>
    Task<EnrollPanelDto?> GetPanelAsync(int classId, string? search, int? majorFilter);

    /// <summary>Xếp nhiều SV vào lớp; mỗi SV phải qua đủ các quy tắc ghi danh, SV hợp lệ được lưu trong một giao dịch.</summary>
    Task<EnrollBatchResult> EnrollAsync(int classId, IReadOnlyCollection<int> userIds);

    /// <summary>Xóa SV khỏi lớp; chặn nếu lớp đã đóng hoặc SV đã có điểm danh / bài nộp.</summary>
    Task<EnrollmentResult> RemoveAsync(int classId, int userId);
}
