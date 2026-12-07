using SIMS.Interfaces;
using SIMS.Models;
using SIMS.Patterns.Strategy;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

public class SubmissionService : ISubmissionService
{
    private const string EssayFolder = "submissions";

    private readonly IAssignmentRepository _assignments;
    private readonly ISubmissionRepository _submissions;
    private readonly IGradingService _grading;
    private readonly IFileStorage _files;
    private readonly AssignmentClock _clock;

    public SubmissionService(IAssignmentRepository assignments, ISubmissionRepository submissions, IGradingService grading,
        IFileStorage files, AssignmentClock clock)
    {
        _assignments = assignments;
        _submissions = submissions;
        _grading = grading;
        _files = files;
        _clock = clock;
    }

    /// <summary>Bài tập của sinh viên (lớp đang học + bài đã nộp ở lớp đã rút), lọc theo tên/lớp/loại.</summary>
    public async Task<StudentAssignmentsViewModel> GetAssignmentsAsync(int studentId, StudentAssignmentFilter filter)
    {
        var rows = await _submissions.ListForStudentAsync(studentId);
        var keyword = filter.Search?.Trim();
        var items = rows
            .Where(r => filter.ClassId is not > 0 || r.ClassId == filter.ClassId)
            .Where(r => string.IsNullOrWhiteSpace(filter.Type) || string.Equals(r.Type, filter.Type, StringComparison.OrdinalIgnoreCase))
            .Where(r => string.IsNullOrEmpty(keyword)
                        || r.Title.Contains(keyword, StringComparison.CurrentCultureIgnoreCase)
                        || r.SubjectName.Contains(keyword, StringComparison.CurrentCultureIgnoreCase))
            .Select(ToItem)
            .ToList();

        return new StudentAssignmentsViewModel
        {
            Filter = filter,
            Items = items,
            Classes = rows.Select(r => (r.ClassId, r.ClassCode)).Distinct().OrderBy(c => c.ClassCode).ToList()
        };
    }

    /// <summary>Chi tiết bài tập phía sinh viên: trạng thái nộp, điểm khi được phép xem, phần xem lại quiz.</summary>
    public async Task<StudentAssignmentDetailViewModel?> GetDetailAsync(int studentId, int assignmentId)
    {
        var detail = await _assignments.GetDetailAsync(assignmentId);
        if (detail == null) return null;

        var enrolled = await _assignments.IsActiveStudentAsync(studentId, detail.ClassId);
        var submission = await _submissions.FindAsync(assignmentId, studentId);
        if (!enrolled && submission == null) return null;

        var info = submission == null ? null : await _submissions.GetInfoAsync(submission.SubmissionId);
        var isOpen = detail.Deadline > _clock.Now;
        var scoreVisible = submission?.Score != null && (detail.IsQuiz || detail.GradesPublishedAt != null);

        IReadOnlyList<QuizQuestionViewModel> review = [];
        var questionCount = 0;
        if (detail.IsQuiz)
        {
            var questions = await _assignments.GetQuestionsAsync(assignmentId);
            questionCount = questions.Count;
            if (submission != null && questions.Count > 0)
            {
                var answers = QuizMapper.Answers(await _submissions.GetDetailsAsync(submission.SubmissionId));
                var correctness = _grading.Grade(detail.Type,
                    new GradingInput(detail.MaxScore, Questions: QuizMapper.Keys(questions), Answers: answers)).Correctness;
                review = QuizMapper.ToViewModels(questions, answers, correctness, reveal: detail.ShowAnswers);
            }
        }

        return new StudentAssignmentDetailViewModel
        {
            Assignment = detail with { IsOpen = isOpen },
            Submission = info == null || scoreVisible ? info : info with { Score = null, Feedback = null, GradedFilePath = null },
            ScoreVisible = scoreVisible,
            IsEnrolled = enrolled,
            CanSubmit = enrolled && isOpen && (detail.IsQuiz ? submission == null : submission?.Score == null),
            QuestionCount = questionCount,
            Review = review,
            Form = new EssaySubmitViewModel { AssignmentId = assignmentId, Note = info?.Content }
        };
    }

    /// <summary>
    /// Nộp hoặc nộp lại bài tự luận (PDF ≤ 5MB + ghi chú). Chỉ sinh viên đang học lớp, còn hạn và bài chưa được chấm.
    /// Nộp lại thì thay file cũ.
    /// </summary>
    public async Task<CourseworkResult> SubmitEssayAsync(int studentId, int assignmentId, UploadedFile? file, string? note)
    {
        var (detail, error) = await CheckCanSubmitAsync(studentId, assignmentId);
        if (error != null) return error;
        if (detail!.IsQuiz) return CourseworkResult.Invalid("Bài này là trắc nghiệm, hãy làm bài trực tuyến.");

        var cleanNote = string.IsNullOrWhiteSpace(note) ? "" : note.Trim();
        if (cleanNote.Length > 2000) return CourseworkResult.Invalid("Ghi chú tối đa 2000 ký tự.");

        var existing = await _submissions.FindAsync(assignmentId, studentId);
        if (existing?.Score != null) return CourseworkResult.Closed("Bài đã được chấm nên không nộp lại được.");
        if (file == null && existing != null)
        {
            existing.Content = cleanNote;
            await _submissions.SaveChangesAsync();
            return CourseworkResult.Ok(existing.SubmissionId, "Đã cập nhật ghi chú bài nộp.");
        }

        var fileError = CourseworkFileRules.Validate(file, CourseworkFileRules.EssayExtensions, CourseworkFileRules.EssayMaxBytes);
        if (fileError != null) return CourseworkResult.Invalid(fileError);

        var path = await _files.SaveAsync(EssayFolder, file!);
        try
        {
            if (existing != null)
            {
                var oldPath = existing.SubmitFilePath;
                existing.SubmitFilePath = path;
                existing.Content = cleanNote;
                existing.SubmittedAt = _clock.Now;
                await _submissions.SaveChangesAsync();
                if (oldPath != path) _files.Delete(oldPath);
                return CourseworkResult.Ok(existing.SubmissionId, "Đã nộp lại bài thành công.");
            }

            var submission = new Submission
            {
                AssignmentId = assignmentId,
                UserId = studentId,
                Content = cleanNote,
                SubmitFilePath = path,
                SubmittedAt = _clock.Now
            };
            if (!await _submissions.TryAddAsync(submission, []))
            {
                _files.Delete(path);
                return CourseworkResult.Closed("Bài đã được nộp ở một phiên khác, hãy tải lại trang.");
            }
            return CourseworkResult.Ok(submission.SubmissionId, "Đã nộp bài thành công.");
        }
        catch
        {
            _files.Delete(path);
            throw;
        }
    }

    /// <summary>Đề quiz để làm: chỉ khi đang học lớp, còn hạn và chưa nộp. Không gửi đáp án xuống trình duyệt.</summary>
    public async Task<(CourseworkResult Result, QuizTakeViewModel? Quiz)> GetQuizAsync(int studentId, int assignmentId)
    {
        var (detail, error) = await CheckCanSubmitAsync(studentId, assignmentId);
        if (error != null) return (error, null);
        if (!detail!.IsQuiz) return (CourseworkResult.Invalid("Bài này là tự luận."), null);
        if (await _submissions.FindAsync(assignmentId, studentId) != null)
            return (CourseworkResult.Closed("Bạn đã nộp bài trắc nghiệm này."), null);

        var questions = await _assignments.GetQuestionsAsync(assignmentId);
        if (questions.Count == 0) return (CourseworkResult.Invalid("Bài trắc nghiệm chưa có câu hỏi."), null);

        return (CourseworkResult.Ok(assignmentId), new QuizTakeViewModel
        {
            Assignment = detail,
            Questions = QuizMapper.ToViewModels(questions)
        });
    }

    /// <summary>
    /// Nộp quiz một lần: chấm ngay bằng QuizGrader (qua GradingService), lưu câu trả lời, điểm và thời điểm chấm.
    /// Câu bỏ trống tính sai.
    /// </summary>
    public async Task<CourseworkResult> SubmitQuizAsync(int studentId, int assignmentId, IReadOnlyDictionary<int, string?> answers)
    {
        var (detail, error) = await CheckCanSubmitAsync(studentId, assignmentId);
        if (error != null) return error;
        if (!detail!.IsQuiz) return CourseworkResult.Invalid("Bài này là tự luận.");
        if (await _submissions.FindAsync(assignmentId, studentId) != null)
            return CourseworkResult.Closed("Bạn đã nộp bài trắc nghiệm này.");

        var questions = await _assignments.GetQuestionsAsync(assignmentId);
        if (questions.Count == 0) return CourseworkResult.Invalid("Bài trắc nghiệm chưa có câu hỏi.");

        // Chỉ nhận câu trả lời của câu hỏi thuộc bài này, cắt độ dài theo cột lưu.
        var cleaned = new Dictionary<int, string?>();
        var details = new List<SubmissionDetail>();
        foreach (var question in questions)
        {
            answers.TryGetValue(question.QuestionId, out var raw);
            var value = string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
            if (QuestionTypes.IsFillBlank(question.QuestionType))
            {
                if (value?.Length > 500) value = value[..500];
                details.Add(new SubmissionDetail { QuestionId = question.QuestionId, AnswerText = value });
            }
            else
            {
                value = value?.ToUpperInvariant();
                if (value != null && !QuestionTypes.OptionKeys.Contains(value)) value = null;
                details.Add(new SubmissionDetail { QuestionId = question.QuestionId, SelectedOption = value });
            }
            cleaned[question.QuestionId] = value;
        }

        var outcome = _grading.Grade(detail.Type,
            new GradingInput(detail.MaxScore, Questions: QuizMapper.Keys(questions), Answers: cleaned));
        var now = _clock.Now;
        var submission = new Submission
        {
            AssignmentId = assignmentId,
            UserId = studentId,
            Content = $"Trắc nghiệm: {outcome.CorrectCount}/{outcome.QuestionCount} câu đúng",
            SubmittedAt = now,
            Score = outcome.Score,
            GradedAt = now
        };
        if (!await _submissions.TryAddAsync(submission, details))
            return CourseworkResult.Closed("Bạn đã nộp bài trắc nghiệm này.");

        return CourseworkResult.Ok(submission.SubmissionId,
            $"Đã nộp bài: {outcome.CorrectCount}/{outcome.QuestionCount} câu đúng, {outcome.Score:0.##}/{detail.MaxScore:0.##} điểm.");
    }

    /// <summary>Bảng điểm theo lớp; trung bình chỉ tính các bài đã có điểm được phép xem, quy về thang 10.</summary>
    public async Task<StudentGradesViewModel> GetGradesAsync(int studentId, int? classId, string? search)
    {
        var rows = await _submissions.ListForStudentAsync(studentId);
        var keyword = search?.Trim();
        var all = rows.Select(ToItem).ToList();
        var visible = all
            .Where(i => classId is not > 0 || i.Row.ClassId == classId)
            .Where(i => string.IsNullOrEmpty(keyword)
                        || i.Row.Title.Contains(keyword, StringComparison.CurrentCultureIgnoreCase)
                        || i.Row.SubjectName.Contains(keyword, StringComparison.CurrentCultureIgnoreCase))
            .ToList();

        var groups = visible
            .GroupBy(i => (i.Row.ClassId, i.Row.ClassCode, i.Row.SubjectName))
            .OrderBy(g => g.Key.ClassCode)
            .Select(g => new StudentGradeGroup(g.Key.ClassId, g.Key.ClassCode, g.Key.SubjectName, Average10(g),
                g.OrderBy(i => i.Row.Deadline).ToList()))
            .ToList();

        return new StudentGradesViewModel
        {
            Groups = groups,
            Classes = rows.Select(r => (r.ClassId, $"{r.ClassCode} — {r.SubjectName}")).Distinct().OrderBy(c => c.Item2).ToList(),
            ClassId = classId,
            Search = keyword,
            OverallAverage10 = Average10(all),
            ScoredCount = all.Count(i => i.VisibleScore != null),
            TotalCount = all.Count,
            Credits = await _submissions.GetActiveCreditsAsync(studentId)
        };
    }

    public async Task<StoredFile?> OpenOwnFileAsync(int studentId, int assignmentId)
    {
        var submission = await _submissions.FindAsync(assignmentId, studentId);
        if (submission?.SubmitFilePath == null) return null;
        var stream = _files.OpenRead(submission.SubmitFilePath);
        var name = StoredFileName.Display(submission.SubmitFilePath);
        return stream == null ? null : new StoredFile(stream, name, StoredFileName.ContentType(name));
    }

    /// <summary>Bản PDF giảng viên đã vẽ chấm; chỉ tải được khi điểm đã được phép xem (đã công bố).</summary>
    public async Task<StoredFile?> OpenGradedFileAsync(int studentId, int assignmentId)
    {
        var detail = await GetDetailAsync(studentId, assignmentId);
        var graded = detail?.Submission?.GradedFilePath;
        if (graded == null) return null;
        var stream = _files.OpenRead(graded);
        return stream == null ? null : new StoredFile(stream, detail!.Submission!.GradedFileName!, "application/pdf");
    }

    private async Task<(AssignmentDetailDto? Detail, CourseworkResult? Error)> CheckCanSubmitAsync(int studentId, int assignmentId)
    {
        var detail = await _assignments.GetDetailAsync(assignmentId);
        if (detail == null) return (null, CourseworkResult.NotFound("Không tìm thấy bài tập."));
        if (!await _assignments.IsActiveStudentAsync(studentId, detail.ClassId))
            return (null, CourseworkResult.Forbidden("Bạn không còn học lớp của bài tập này."));
        if (detail.Deadline <= _clock.Now) return (null, CourseworkResult.Closed("Đã hết hạn nộp bài."));
        return (detail with { IsOpen = true }, null);
    }

    private StudentAssignmentItem ToItem(StudentAssignmentRowDto row) =>
        new(row, row.Deadline > _clock.Now,
            row.Score != null && (AssignmentTypes.IsQuiz(row.Type) || row.GradesPublishedAt != null));

    private static double? Average10(IEnumerable<StudentAssignmentItem> items)
    {
        var scores = items.Where(i => i.VisibleScore != null && i.Row.MaxScore > 0)
            .Select(i => i.VisibleScore!.Value * 10 / i.Row.MaxScore)
            .ToList();
        return scores.Count == 0 ? null : Math.Round(scores.Average(), 2);
    }
}
