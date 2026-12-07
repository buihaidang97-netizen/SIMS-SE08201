using SIMS.Models;

namespace SIMS.Interfaces;

/// <summary>Sinh viên xem bài, nộp tự luận (PDF), làm quiz và xem bảng điểm của chính mình.</summary>
public interface ISubmissionService
{
    Task<StudentAssignmentsViewModel> GetAssignmentsAsync(int studentId, StudentAssignmentFilter filter);
    Task<StudentAssignmentDetailViewModel?> GetDetailAsync(int studentId, int assignmentId);
    Task<CourseworkResult> SubmitEssayAsync(int studentId, int assignmentId, UploadedFile? file, string? note);
    Task<(CourseworkResult Result, QuizTakeViewModel? Quiz)> GetQuizAsync(int studentId, int assignmentId);
    Task<CourseworkResult> SubmitQuizAsync(int studentId, int assignmentId, IReadOnlyDictionary<int, string?> answers);
    Task<StudentGradesViewModel> GetGradesAsync(int studentId, int? classId, string? search);
    Task<StoredFile?> OpenOwnFileAsync(int studentId, int assignmentId);

    /// <summary>Bản bài làm có nét chấm của giảng viên, sau khi điểm được công bố.</summary>
    Task<StoredFile?> OpenGradedFileAsync(int studentId, int assignmentId);
}
