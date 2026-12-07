using SIMS.Interfaces;
using SIMS.Models;
using SIMS.Patterns.Strategy;

namespace SIMS.Services;

public class GradingService : IGradingService
{
    private const string GradedFolder = "graded";
    public const int MaxAnnotatedPages = 60;
    public const long MaxPageBytes = 4 * 1024 * 1024;

    private readonly IReadOnlyList<IAssignmentGrader> _graders;
    private readonly IAssignmentRepository _assignments;
    private readonly ISubmissionRepository _submissions;
    private readonly IFileStorage _files;
    private readonly AssignmentClock _clock;
    private readonly IAnnotatedPdfBuilder _pdfBuilder;

    public GradingService(IEnumerable<IAssignmentGrader> graders, IAssignmentRepository assignments,
        ISubmissionRepository submissions, IFileStorage files, AssignmentClock clock, IAnnotatedPdfBuilder pdfBuilder)
    {
        _pdfBuilder = pdfBuilder;
        _graders = graders.ToList();
        _assignments = assignments;
        _submissions = submissions;
        _files = files;
        _clock = clock;
    }

    /// <summary>
    /// Strategy: chọn grader có AssignmentType trùng loại bài (không phân biệt hoa thường) rồi giao việc chấm cho nó.
    /// Service không biết chi tiết cách chấm từng loại, nên thêm loại bài mới không phải sửa hàm này.
    /// </summary>
    public GradeOutcome Grade(string assignmentType, GradingInput input)
    {
        var grader = _graders.FirstOrDefault(g => string.Equals(g.AssignmentType, assignmentType?.Trim(), StringComparison.OrdinalIgnoreCase))
                     ?? throw new NotSupportedException($"Chưa có cách chấm cho loại bài '{assignmentType}'.");
        return grader.Grade(input);
    }

    /// <summary>Bảng chấm của giảng viên phụ trách: sĩ số, đã nộp/chưa nộp/chờ chấm; lọc theo trạng thái và tìm theo tên/mã/email.</summary>
    public async Task<GradingBoardViewModel?> GetBoardAsync(int teacherId, int assignmentId, string? filter, string? search)
    {
        var assignment = await GetOwnedAsync(teacherId, assignmentId);
        if (assignment == null) return null;

        var rows = await _submissions.GetGradingRowsAsync(assignmentId, assignment.ClassId);
        var normalizedFilter = filter is GradingBoardViewModel.FilterSubmitted or GradingBoardViewModel.FilterMissing or GradingBoardViewModel.FilterWaiting
            ? filter : GradingBoardViewModel.FilterAll;
        var keyword = search?.Trim();

        var visible = rows.Where(r => normalizedFilter switch
            {
                GradingBoardViewModel.FilterSubmitted => r.HasSubmitted,
                GradingBoardViewModel.FilterMissing => !r.HasSubmitted,
                GradingBoardViewModel.FilterWaiting => r.IsWaiting,
                _ => true
            })
            .Where(r => string.IsNullOrEmpty(keyword)
                        || r.FullName.Contains(keyword, StringComparison.CurrentCultureIgnoreCase)
                        || (r.StudentCode ?? "").Contains(keyword, StringComparison.OrdinalIgnoreCase)
                        || r.Email.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return new GradingBoardViewModel
        {
            Assignment = assignment,
            Rows = visible,
            Filter = normalizedFilter,
            Search = keyword,
            Total = rows.Count,
            Submitted = rows.Count(r => r.HasSubmitted),
            Missing = rows.Count(r => !r.HasSubmitted),
            Waiting = rows.Count(r => r.IsWaiting),
            Graded = rows.Count(r => r.IsGraded)
        };
    }

    /// <summary>Chi tiết một bài nộp để chấm: quiz kèm bài làm/đáp án, nút sinh viên trước/sau trong danh sách đã nộp.</summary>
    public async Task<GradeSubmissionViewModel?> GetSubmissionAsync(int teacherId, int submissionId)
    {
        var submission = await _submissions.GetInfoAsync(submissionId);
        if (submission == null) return null;
        var assignment = await GetOwnedAsync(teacherId, submission.AssignmentId);
        if (assignment == null) return null;

        IReadOnlyList<QuizQuestionViewModel> review = [];
        if (assignment.IsQuiz)
        {
            var questions = await _assignments.GetQuestionsAsync(assignment.AssignmentId);
            var answers = QuizMapper.Answers(await _submissions.GetDetailsAsync(submissionId));
            var correctness = questions.Count == 0 ? null
                : Grade(assignment.Type, new GradingInput(assignment.MaxScore, Questions: QuizMapper.Keys(questions), Answers: answers)).Correctness;
            review = QuizMapper.ToViewModels(questions, answers, correctness, reveal: true);
        }

        var submittedIds = (await _submissions.GetGradingRowsAsync(assignment.AssignmentId, assignment.ClassId))
            .Where(r => r.SubmissionId.HasValue).Select(r => r.SubmissionId!.Value).ToList();
        var index = submittedIds.IndexOf(submissionId);

        return new GradeSubmissionViewModel
        {
            Assignment = assignment,
            Submission = submission,
            Review = review,
            PreviousSubmissionId = index > 0 ? submittedIds[index - 1] : null,
            NextSubmissionId = index >= 0 && index < submittedIds.Count - 1 ? submittedIds[index + 1] : null,
            Form = new GradeFormViewModel { SubmissionId = submissionId, Score = submission.Score, Feedback = submission.Feedback }
        };
    }

    /// <summary>
    /// Chấm một bài nộp bằng grader theo loại bài: tự luận dùng điểm giảng viên nhập, quiz chấm lại từ câu trả lời đã lưu
    /// (điểm nhập tay bị bỏ qua). Lưu điểm, nhận xét và thời điểm chấm.
    /// Bài tự luận có thể kèm các trang đã vẽ chấm: ghép thành PDF "bài đã chấm" thay bản cũ; removeAnnotation thì gỡ bản đã chấm.
    /// </summary>
    public async Task<CourseworkResult> GradeAsync(int teacherId, int submissionId, double? score, string? feedback,
        IReadOnlyList<UploadedFile>? annotatedPages = null, bool removeAnnotation = false)
    {
        var submission = await _submissions.FindByIdAsync(submissionId);
        if (submission == null) return CourseworkResult.NotFound("Không tìm thấy bài nộp.");
        var assignment = await GetOwnedAsync(teacherId, submission.AssignmentId);
        if (assignment == null) return CourseworkResult.Forbidden("Bạn không phụ trách lớp của bài tập này.");

        var note = string.IsNullOrWhiteSpace(feedback) ? null : feedback.Trim();
        if (note?.Length > 2000) return CourseworkResult.Invalid("Nhận xét tối đa 2000 ký tự.");

        List<byte[]>? pages = null;
        if (annotatedPages is { Count: > 0 })
        {
            if (assignment.IsQuiz || submission.SubmitFilePath == null)
                return CourseworkResult.Invalid("Chỉ vẽ chấm được trên bài tự luận có file PDF.");
            (pages, var pageError) = await ReadPagesAsync(annotatedPages);
            if (pageError != null) return CourseworkResult.Invalid(pageError);
        }

        var input = new GradingInput(assignment.MaxScore, ManualScore: score);
        if (assignment.IsQuiz)
        {
            var questions = await _assignments.GetQuestionsAsync(assignment.AssignmentId);
            input = input with
            {
                Questions = QuizMapper.Keys(questions),
                Answers = QuizMapper.Answers(await _submissions.GetDetailsAsync(submissionId))
            };
        }

        GradeOutcome outcome;
        try
        {
            outcome = Grade(assignment.Type, input);
        }
        catch (ArgumentException ex)
        {
            return CourseworkResult.Invalid(FirstLine(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return CourseworkResult.Invalid(ex.Message);
        }

        var oldGraded = submission.GradedCanvasPath;
        string? newGraded = null;
        if (pages != null)
        {
            using var pdf = new MemoryStream(_pdfBuilder.Build(pages));
            newGraded = await _files.SaveAsync(GradedFolder, new UploadedFile("bai-da-cham.pdf", pdf.Length, pdf));
            submission.GradedCanvasPath = newGraded;
        }
        else if (removeAnnotation)
        {
            submission.GradedCanvasPath = null;
        }

        submission.Score = outcome.Score;
        submission.Feedback = note;
        submission.GradedAt = _clock.Now;
        try
        {
            await _submissions.SaveChangesAsync();
        }
        catch
        {
            _files.Delete(newGraded);
            throw;
        }
        if (oldGraded != null && oldGraded != submission.GradedCanvasPath) _files.Delete(oldGraded);

        var message = outcome.QuestionCount is { } total
            ? $"Đã chấm tự động: {outcome.CorrectCount}/{total} câu đúng, {outcome.Score:0.##}/{assignment.MaxScore:0.##} điểm."
            : $"Đã lưu điểm {outcome.Score:0.##}/{assignment.MaxScore:0.##}.";
        return CourseworkResult.Ok(submissionId, message);
    }

    /// <summary>Công bố điểm cả lớp: từ lúc này sinh viên thấy điểm và nhận xét bài tự luận (quiz luôn thấy ngay).</summary>
    public async Task<CourseworkResult> PublishAsync(int teacherId, int assignmentId)
    {
        var detail = await GetOwnedAsync(teacherId, assignmentId);
        if (detail == null) return CourseworkResult.NotFound("Không tìm thấy bài tập trong lớp bạn phụ trách.");
        if (detail.GradesPublishedAt != null) return CourseworkResult.Ok(assignmentId, "Điểm của bài này đã được công bố trước đó.");

        var assignment = await _assignments.FindAsync(assignmentId);
        if (assignment == null) return CourseworkResult.NotFound();
        assignment.GradesPublishedAt = _clock.Now;
        await _assignments.SaveChangesAsync();
        return CourseworkResult.Ok(assignmentId, "Đã công bố điểm cho cả lớp.");
    }

    public async Task<StoredFile?> OpenSubmissionFileAsync(int teacherId, int submissionId)
    {
        var submission = await _submissions.GetInfoAsync(submissionId);
        if (submission?.SubmitFilePath == null || await GetOwnedAsync(teacherId, submission.AssignmentId) == null) return null;
        var stream = _files.OpenRead(submission.SubmitFilePath);
        return stream == null ? null : new StoredFile(stream, submission.FileName!, StoredFileName.ContentType(submission.FileName));
    }

    /// <summary>Bản PDF đã vẽ chấm của bài nộp (giảng viên phụ trách xem lại).</summary>
    public async Task<StoredFile?> OpenGradedFileAsync(int teacherId, int submissionId)
    {
        var submission = await _submissions.GetInfoAsync(submissionId);
        if (submission?.GradedFilePath == null || await GetOwnedAsync(teacherId, submission.AssignmentId) == null) return null;
        var stream = _files.OpenRead(submission.GradedFilePath);
        return stream == null ? null : new StoredFile(stream, submission.GradedFileName!, "application/pdf");
    }

    /// <summary>Đọc các trang ảnh gửi từ trình duyệt: tối đa 60 trang, mỗi trang ≤ 4MB, phải là JPEG hoặc PNG thật.</summary>
    private static async Task<(List<byte[]>? Pages, string? Error)> ReadPagesAsync(IReadOnlyList<UploadedFile> files)
    {
        if (files.Count > MaxAnnotatedPages) return (null, $"Bài chấm tối đa {MaxAnnotatedPages} trang.");
        var pages = new List<byte[]>(files.Count);
        foreach (var file in files)
        {
            if (file.Length <= 0 || file.Length > MaxPageBytes) return (null, "Mỗi trang bài chấm phải nhỏ hơn 4MB.");
            using var copy = new MemoryStream();
            await file.Content.CopyToAsync(copy);
            var bytes = copy.ToArray();
            if (bytes.Length > MaxPageBytes || !IsImage(bytes)) return (null, "Trang bài chấm không phải ảnh hợp lệ.");
            pages.Add(bytes);
        }
        return (pages, null);
    }

    private static bool IsImage(byte[] bytes) =>
        bytes is [0xFF, 0xD8, 0xFF, ..] || bytes is [0x89, 0x50, 0x4E, 0x47, ..];

    private async Task<AssignmentDetailDto?> GetOwnedAsync(int teacherId, int assignmentId)
    {
        var assignment = await _assignments.GetDetailAsync(assignmentId);
        return assignment != null && assignment.TeacherId == teacherId
            ? assignment with { IsOpen = assignment.Deadline > _clock.Now }
            : null;
    }

    // ArgumentException thêm "(Parameter 'x')" vào Message; chỉ giữ câu tiếng Việt.
    private static string FirstLine(string message)
    {
        var index = message.IndexOf(" (Parameter", StringComparison.Ordinal);
        return index > 0 ? message[..index] : message;
    }
}
