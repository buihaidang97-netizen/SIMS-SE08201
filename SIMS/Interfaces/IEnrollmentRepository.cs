using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

public interface IEnrollmentRepository
{
    Task<EnrollmentClassInfo?> GetClassAsync(int classId);
    Task<int> CountActiveAsync(int classId);

    /// <summary>Mọi SV đã có bản ghi trong lớp (unique UserId + ClassId), bất kể trạng thái.</summary>
    Task<List<int>> GetEnrolledUserIdsAsync(int classId);
    Task<List<EnrollmentStudentInfo>> GetStudentsAsync(IReadOnlyCollection<int> userIds);

    /// <summary>SV đang hoạt động chưa ở lớp, lọc theo từ khóa (mã/tên/email) và ngành; trả tổng số + tối đa <paramref name="take"/> dòng.</summary>
    Task<(int Total, List<AvailableStudentDto> Students)> SearchAvailableAsync(int classId, string? search, int? majorId, int take);
    Task<List<ClassOptionDto>> GetMajorOptionsAsync();

    /// <summary>Thêm các bản ghi ghi danh. Trả false nếu vướng unique (SV vừa được xếp ở phiên khác) và không lưu gì.</summary>
    Task<bool> AddAsync(IReadOnlyList<Enrollment> enrollments);
    Task<Enrollment?> FindAsync(int classId, int userId);

    /// <summary>SV đã có điểm danh trong buổi của lớp hoặc bài nộp cho bài tập của lớp.</summary>
    Task<bool> HasLearningDataAsync(int classId, int userId);
    Task RemoveAsync(Enrollment enrollment);

    /// <summary>Chạy <paramref name="work"/> trong một giao dịch (SQL Server: Serializable để không vượt sĩ số khi bấm đồng thời).</summary>
    Task<T> InTransactionAsync<T>(Func<Task<T>> work);
}
