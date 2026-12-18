using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

// [INTERFACE REPOSITORY BÀI NỘP] Cài đặt: SIMS/Repositories/SubmissionRepository.cs
// Dùng ở SubmissionService và GradingService.

/// <summary>Truy cập bài nộp và câu trả lời quiz.</summary>
public interface ISubmissionRepository
{
    /// <summary>Bài tập của các lớp sinh viên đang học, cộng bài đã nộp ở lớp đã rút, kèm bài nộp của chính sinh viên.</summary>
    Task<List<StudentAssignmentRowDto>> ListForStudentAsync(int studentId);

    /// <summary>Tổng tín chỉ các môn của lớp đang ghi danh Active.</summary>
    Task<int> GetActiveCreditsAsync(int studentId);

    // Bài nộp của SV cho 1 bài tập (có tracking).
    Task<Submission?> FindAsync(int assignmentId, int studentId);
    // Bài nộp theo Id (có tracking, để chấm).
    Task<Submission?> FindByIdAsync(int submissionId);
    // Bài nộp + thông tin SV (chỉ đọc).
    Task<SubmissionInfoDto?> GetInfoAsync(int submissionId);
    // Câu trả lời quiz.
    Task<List<SubmissionDetail>> GetDetailsAsync(int submissionId);

    /// <summary>Sinh viên Active của lớp + bài nộp; thêm cả người đã rút lớp nhưng còn bài nộp.</summary>
    Task<List<GradingRowDto>> GetGradingRowsAsync(int assignmentId, int classId);

    /// <summary>Thêm bài nộp và câu trả lời trong một transaction. False khi đã có bài nộp (trùng UserId + AssignmentId).</summary>
    Task<bool> TryAddAsync(Submission submission, IReadOnlyList<SubmissionDetail> details);

    Task SaveChangesAsync();
}
