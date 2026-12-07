using SIMS.Models;

namespace SIMS.Interfaces;

/// <summary>Đọc dữ liệu cho trang Lớp phụ trách. Không ghi gì: điểm danh lưu qua IAttendanceService của Ngọc.</summary>
public interface ITeacherClassRepository
{
    /// <summary>Các lớp có TeacherId = <paramref name="teacherId"/>, kèm sĩ số và ngày + ca từng buổi.</summary>
    Task<List<TeacherClassRow>> GetClassesAsync(int teacherId);
    Task<TeacherClassHeadRow?> GetHeadAsync(int classId);

    /// <summary>Buổi học theo thứ tự thời gian (Number đánh từ 1) kèm số lượt P / L / A đã lưu.</summary>
    Task<List<TeacherClassSessionDto>> GetSessionsAsync(int classId);

    /// <summary>SV ghi danh Active (role STUDENT) kèm tổng P / L / A trên các buổi của lớp.</summary>
    Task<List<TeacherClassStudentDto>> GetStudentsAsync(int classId);
}
