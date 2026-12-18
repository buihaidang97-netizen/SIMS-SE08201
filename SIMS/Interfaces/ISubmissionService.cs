using SIMS.Models;

namespace SIMS.Interfaces;

// [INTERFACE SERVICE NỘP BÀI - SINH VIÊN] Cài đặt: SIMS/Services/SubmissionService.cs ; dùng ở SubmissionController.

/// <summary>Sinh viên xem bài, nộp tự luận (PDF), làm quiz và xem bảng điểm của chính mình.</summary>
public interface ISubmissionService
{
    // Danh sách bài của SV (/Submission).
    Task<StudentAssignmentsViewModel> GetAssignmentsAsync(int studentId, StudentAssignmentFilter filter);
    // Chi tiết bài phía SV (/Submission/Details/{id}).
    Task<StudentAssignmentDetailViewModel?> GetDetailAsync(int studentId, int assignmentId);
    // Nộp / nộp lại tự luận.
    Task<CourseworkResult> SubmitEssayAsync(int studentId, int assignmentId, UploadedFile? file, string? note);
    // Lấy đề quiz để làm.
    Task<(CourseworkResult Result, QuizTakeViewModel? Quiz)> GetQuizAsync(int studentId, int assignmentId);
    // Nộp quiz + chấm tự động.
    Task<CourseworkResult> SubmitQuizAsync(int studentId, int assignmentId, IReadOnlyDictionary<int, string?> answers);
    // Bảng điểm (/Submission/Grades).
    Task<StudentGradesViewModel> GetGradesAsync(int studentId, int? classId, string? search);
    // Tải lại file mình đã nộp.
    Task<StoredFile?> OpenOwnFileAsync(int studentId, int assignmentId);

    /// <summary>Bản bài làm có nét chấm của giảng viên, sau khi điểm được công bố.</summary>
    Task<StoredFile?> OpenGradedFileAsync(int studentId, int assignmentId);
}
