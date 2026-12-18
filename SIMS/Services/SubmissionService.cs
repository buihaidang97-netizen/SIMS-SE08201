using SIMS.Interfaces;
using SIMS.Models;
using SIMS.Patterns.Strategy;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

// ============================================================================
// [SERVICE NGHIỆP VỤ NỘP BÀI - phía SINH VIÊN]  - được SubmissionController gọi.
// Tính năng / hàm chính:
//   - GetAssignmentsAsync : danh sách bài tập của SV (lọc theo tên/môn, lớp, loại)
//   - GetDetailAsync      : chi tiết bài phía SV (trạng thái nộp, điểm nếu được xem, xem lại quiz)
//   - SubmitEssayAsync    : NỘP / NỘP LẠI bài TỰ LUẬN (PDF <= 5MB + ghi chú <= 2000)
//   - GetQuizAsync        : lấy đề QUIZ để làm (không kèm đáp án)
//   - SubmitQuizAsync     : NỘP QUIZ 1 lần + CHẤM TỰ ĐỘNG (QuizGrader qua GradingService - Strategy pattern)
//   - GetGradesAsync      : BẢNG ĐIỂM theo lớp, điểm TB quy về THANG 10, số tín chỉ đang học
//   - OpenOwnFileAsync    : tải lại file bài của chính mình
//   - OpenGradedFileAsync : tải bài GV đã vẽ chấm (chỉ sau khi công bố điểm)
//   - CheckCanSubmitAsync : điều kiện được nộp (đang học lớp + còn hạn)
// ============================================================================
public class SubmissionService : ISubmissionService
{
    // Thư mục con lưu bài nộp tự luận: App_Data/uploads/submissions/
    private const string EssayFolder = "submissions";

    // Phụ thuộc inject qua DI.
    private readonly IAssignmentRepository _assignments;   // đọc thông tin bài tập, câu hỏi, kiểm tra SV thuộc lớp
    private readonly ISubmissionRepository _submissions;   // đọc/ghi bảng submissions + submission_details
    private readonly IGradingService _grading;             // chấm điểm (chọn grader theo loại bài - Strategy)
    private readonly IFileStorage _files;                  // lưu/xóa/mở file PDF
    private readonly AssignmentClock _clock;               // giờ hiện tại (để so hạn nộp)

    public SubmissionService(IAssignmentRepository assignments, ISubmissionRepository submissions, IGradingService grading,
        IFileStorage files, AssignmentClock clock)
    {
        _assignments = assignments;
        _submissions = submissions;
        _grading = grading;
        _files = files;
        _clock = clock;
    }

    // ---------------- DANH SÁCH BÀI TẬP CỦA SV ----------------
    /// <summary>Bài tập của sinh viên (lớp đang học + bài đã nộp ở lớp đã rút), lọc theo tên/lớp/loại.</summary>
    public async Task<StudentAssignmentsViewModel> GetAssignmentsAsync(int studentId, StudentAssignmentFilter filter)
    {
        // Lấy toàn bộ bài của SV từ DB, sau đó lọc trong bộ nhớ (LINQ to Objects).
        var rows = await _submissions.ListForStudentAsync(studentId);
        var keyword = filter.Search?.Trim();
        var items = rows
            // Lọc theo lớp (ClassId > 0 mới lọc).
            .Where(r => filter.ClassId is not > 0 || r.ClassId == filter.ClassId)
            // Lọc theo loại bài Essay/Quiz.
            .Where(r => string.IsNullOrWhiteSpace(filter.Type) || string.Equals(r.Type, filter.Type, StringComparison.OrdinalIgnoreCase))
            // Tìm theo tên bài hoặc tên môn, không phân biệt hoa thường.
            .Where(r => string.IsNullOrEmpty(keyword)
                        || r.Title.Contains(keyword, StringComparison.CurrentCultureIgnoreCase)
                        || r.SubjectName.Contains(keyword, StringComparison.CurrentCultureIgnoreCase))
            // Đổi sang StudentAssignmentItem (thêm cờ còn hạn + điểm có được xem không).
            .Select(ToItem)
            .ToList();

        return new StudentAssignmentsViewModel
        {
            Filter = filter,
            Items = items,
            // Danh sách lớp (không trùng) cho dropdown lọc.
            Classes = rows.Select(r => (r.ClassId, r.ClassCode)).Distinct().OrderBy(c => c.ClassCode).ToList()
        };
    }

    // ---------------- CHI TIẾT BÀI TẬP PHÍA SV ----------------
    /// <summary>Chi tiết bài tập phía sinh viên: trạng thái nộp, điểm khi được phép xem, phần xem lại quiz.</summary>
    public async Task<StudentAssignmentDetailViewModel?> GetDetailAsync(int studentId, int assignmentId)
    {
        var detail = await _assignments.GetDetailAsync(assignmentId);
        if (detail == null) return null;

        // KIỂM TRA QUYỀN: SV đang học lớp (Enrollment Active) HOẶC đã từng nộp bài này (lớp đã rút vẫn xem lại được bài cũ).
        var enrolled = await _assignments.IsActiveStudentAsync(studentId, detail.ClassId);
        var submission = await _submissions.FindAsync(assignmentId, studentId);
        if (!enrolled && submission == null) return null;

        var info = submission == null ? null : await _submissions.GetInfoAsync(submission.SubmissionId);
        var isOpen = detail.Deadline > _clock.Now;
        // QUY TẮC HIỆN ĐIỂM: quiz -> hiện ngay; tự luận -> chỉ khi GV đã bấm "Công bố điểm" (GradesPublishedAt != null).
        var scoreVisible = submission?.Score != null && (detail.IsQuiz || detail.GradesPublishedAt != null);

        // Phần XEM LẠI QUIZ: chấm lại câu trả lời đã lưu để biết câu nào đúng/sai.
        IReadOnlyList<QuizQuestionViewModel> review = [];
        var questionCount = 0;
        if (detail.IsQuiz)
        {
            var questions = await _assignments.GetQuestionsAsync(assignmentId);
            questionCount = questions.Count;
            if (submission != null && questions.Count > 0)
            {
                // Đọc các câu trả lời SV đã nộp (bảng submission_details).
                var answers = QuizMapper.Answers(await _submissions.GetDetailsAsync(submission.SubmissionId));
                // Dùng lại GradingService.Grade (QuizGrader) để lấy danh sách đúng/sai từng câu (Correctness).
                var correctness = _grading.Grade(detail.Type,
                    new GradingInput(detail.MaxScore, Questions: QuizMapper.Keys(questions), Answers: answers)).Correctness;
                // reveal = ShowAnswers: GV có bật "Cho xem đáp án" thì SV mới thấy đáp án đúng + giải thích.
                review = QuizMapper.ToViewModels(questions, answers, correctness, reveal: detail.ShowAnswers);
            }
        }

        return new StudentAssignmentDetailViewModel
        {
            Assignment = detail with { IsOpen = isOpen },
            // Điểm chưa được xem -> xóa Score/Feedback/GradedFilePath trước khi đưa ra view (không lộ điểm sớm).
            Submission = info == null || scoreVisible ? info : info with { Score = null, Feedback = null, GradedFilePath = null },
            ScoreVisible = scoreVisible,
            IsEnrolled = enrolled,
            // ĐƯỢC NỘP khi: đang học + còn hạn + (quiz: chưa nộp lần nào / tự luận: chưa được chấm).
            CanSubmit = enrolled && isOpen && (detail.IsQuiz ? submission == null : submission?.Score == null),
            QuestionCount = questionCount,
            Review = review,
            // Form nộp bài: điền sẵn ghi chú cũ.
            Form = new EssaySubmitViewModel { AssignmentId = assignmentId, Note = info?.Content }
        };
    }

    // ======================== NỘP BÀI TỰ LUẬN ========================
    /// <summary>
    /// Nộp hoặc nộp lại bài tự luận (PDF ≤ 5MB + ghi chú). Chỉ sinh viên đang học lớp, còn hạn và bài chưa được chấm.
    /// Nộp lại thì thay file cũ.
    /// </summary>
    public async Task<CourseworkResult> SubmitEssayAsync(int studentId, int assignmentId, UploadedFile? file, string? note)
    {
        // BƯỚC 1 - Điều kiện chung: bài tồn tại, SV đang học lớp, còn hạn.
        var (detail, error) = await CheckCanSubmitAsync(studentId, assignmentId);
        if (error != null) return error;
        // Bài quiz không nộp file.
        if (detail!.IsQuiz) return CourseworkResult.Invalid("Bài này là trắc nghiệm, hãy làm bài trực tuyến.");

        // BƯỚC 2 - Ghi chú tối đa 2000 ký tự.
        var cleanNote = string.IsNullOrWhiteSpace(note) ? "" : note.Trim();
        if (cleanNote.Length > 2000) return CourseworkResult.Invalid("Ghi chú tối đa 2000 ký tự.");

        // BƯỚC 3 - Đã có bài nộp chưa? Đã được chấm (Score != null) thì KHÔNG cho nộp lại.
        var existing = await _submissions.FindAsync(assignmentId, studentId);
        if (existing?.Score != null) return CourseworkResult.Closed("Bài đã được chấm nên không nộp lại được.");
        // Đã nộp rồi và lần này không chọn file -> chỉ cập nhật ghi chú.
        if (file == null && existing != null)
        {
            existing.Content = cleanNote;
            await _submissions.SaveChangesAsync();
            return CourseworkResult.Ok(existing.SubmissionId, "Đã cập nhật ghi chú bài nộp.");
        }

        // BƯỚC 4 - Kiểm tra file: bắt buộc, đuôi .pdf, <= 5MB, 5 byte đầu là "%PDF-" (CourseworkFileRules.Validate).
        var fileError = CourseworkFileRules.Validate(file, CourseworkFileRules.EssayExtensions, CourseworkFileRules.EssayMaxBytes);
        if (fileError != null) return CourseworkResult.Invalid(fileError);

        // BƯỚC 5 - Lưu file lên ổ đĩa (tên file ngẫu nhiên do LocalFileStorage sinh).
        var path = await _files.SaveAsync(EssayFolder, file!);
        try
        {
            // 5a - NỘP LẠI: thay đường dẫn file + ghi chú + thời gian nộp, sau đó xóa file cũ.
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

            // 5b - NỘP LẦN ĐẦU: tạo bản ghi Submission mới.
            var submission = new Submission
            {
                AssignmentId = assignmentId,
                UserId = studentId,
                Content = cleanNote,
                SubmitFilePath = path,
                SubmittedAt = _clock.Now
            };
            // TryAddAsync trả false khi vi phạm ràng buộc UNIQUE (AssignmentId, UserId) -> chống nộp trùng
            // khi SV bấm nộp 2 lần / mở 2 tab cùng lúc.
            if (!await _submissions.TryAddAsync(submission, []))
            {
                _files.Delete(path);
                return CourseworkResult.Closed("Bài đã được nộp ở một phiên khác, hãy tải lại trang.");
            }
            return CourseworkResult.Ok(submission.SubmissionId, "Đã nộp bài thành công.");
        }
        catch
        {
            // Lỗi DB -> xóa file vừa lưu, tránh file rác.
            _files.Delete(path);
            throw;
        }
    }

    // ======================== LẤY ĐỀ QUIZ ĐỂ LÀM ========================
    /// <summary>Đề quiz để làm: chỉ khi đang học lớp, còn hạn và chưa nộp. Không gửi đáp án xuống trình duyệt.</summary>
    public async Task<(CourseworkResult Result, QuizTakeViewModel? Quiz)> GetQuizAsync(int studentId, int assignmentId)
    {
        var (detail, error) = await CheckCanSubmitAsync(studentId, assignmentId);
        if (error != null) return (error, null);
        if (!detail!.IsQuiz) return (CourseworkResult.Invalid("Bài này là tự luận."), null);
        // Quiz chỉ làm 1 lần.
        if (await _submissions.FindAsync(assignmentId, studentId) != null)
            return (CourseworkResult.Closed("Bạn đã nộp bài trắc nghiệm này."), null);

        var questions = await _assignments.GetQuestionsAsync(assignmentId);
        if (questions.Count == 0) return (CourseworkResult.Invalid("Bài trắc nghiệm chưa có câu hỏi."), null);

        return (CourseworkResult.Ok(assignmentId), new QuizTakeViewModel
        {
            Assignment = detail,
            // Gọi ToViewModels KHÔNG có reveal -> mặc định không đưa đáp án đúng ra HTML (SV không xem source để gian lận được).
            Questions = QuizMapper.ToViewModels(questions)
        });
    }

    // ======================== NỘP QUIZ + CHẤM TỰ ĐỘNG ========================
    /// <summary>
    /// Nộp quiz một lần: chấm ngay bằng QuizGrader (qua GradingService), lưu câu trả lời, điểm và thời điểm chấm.
    /// Câu bỏ trống tính sai.
    /// </summary>
    public async Task<CourseworkResult> SubmitQuizAsync(int studentId, int assignmentId, IReadOnlyDictionary<int, string?> answers)
    {
        // BƯỚC 1 - Điều kiện: đang học lớp, còn hạn, là quiz, chưa nộp.
        var (detail, error) = await CheckCanSubmitAsync(studentId, assignmentId);
        if (error != null) return error;
        if (!detail!.IsQuiz) return CourseworkResult.Invalid("Bài này là tự luận.");
        if (await _submissions.FindAsync(assignmentId, studentId) != null)
            return CourseworkResult.Closed("Bạn đã nộp bài trắc nghiệm này.");

        var questions = await _assignments.GetQuestionsAsync(assignmentId);
        if (questions.Count == 0) return CourseworkResult.Invalid("Bài trắc nghiệm chưa có câu hỏi.");

        // BƯỚC 2 - Làm sạch câu trả lời.
        // Chỉ nhận câu trả lời của câu hỏi thuộc bài này, cắt độ dài theo cột lưu.
        var cleaned = new Dictionary<int, string?>();
        var details = new List<SubmissionDetail>();
        foreach (var question in questions)
        {
            // Duyệt theo câu hỏi của BÀI (không duyệt theo dữ liệu gửi lên) -> bỏ qua Id câu hỏi lạ do người dùng tự thêm.
            answers.TryGetValue(question.QuestionId, out var raw);
            var value = string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
            if (QuestionTypes.IsFillBlank(question.QuestionType))
            {
                // Câu điền khuyết: lưu text, tối đa 500 ký tự (độ dài cột AnswerText).
                if (value?.Length > 500) value = value[..500];
                details.Add(new SubmissionDetail { QuestionId = question.QuestionId, AnswerText = value });
            }
            else
            {
                // Câu A-D: chỉ chấp nhận A/B/C/D, giá trị khác coi như bỏ trống.
                value = value?.ToUpperInvariant();
                if (value != null && !QuestionTypes.OptionKeys.Contains(value)) value = null;
                details.Add(new SubmissionDetail { QuestionId = question.QuestionId, SelectedOption = value });
            }
            cleaned[question.QuestionId] = value;
        }

        // BƯỚC 3 - CHẤM ĐIỂM: GradingService chọn QuizGrader theo detail.Type = "Quiz" (Strategy pattern).
        // Điểm = số câu đúng × thang điểm / tổng số câu.
        var outcome = _grading.Grade(detail.Type,
            new GradingInput(detail.MaxScore, Questions: QuizMapper.Keys(questions), Answers: cleaned));
        var now = _clock.Now;
        // BƯỚC 4 - Tạo Submission đã có điểm + thời điểm chấm luôn.
        var submission = new Submission
        {
            AssignmentId = assignmentId,
            UserId = studentId,
            Content = $"Trắc nghiệm: {outcome.CorrectCount}/{outcome.QuestionCount} câu đúng",
            SubmittedAt = now,
            Score = outcome.Score,
            GradedAt = now
        };
        // BƯỚC 5 - Lưu Submission + các SubmissionDetail (từng câu trả lời). Trùng UNIQUE -> báo đã nộp.
        if (!await _submissions.TryAddAsync(submission, details))
            return CourseworkResult.Closed("Bạn đã nộp bài trắc nghiệm này.");

        // Banner kết quả: "x/y câu đúng, điểm/thang điểm".
        return CourseworkResult.Ok(submission.SubmissionId,
            $"Đã nộp bài: {outcome.CorrectCount}/{outcome.QuestionCount} câu đúng, {outcome.Score:0.##}/{detail.MaxScore:0.##} điểm.");
    }

    // ======================== BẢNG ĐIỂM SINH VIÊN ========================
    /// <summary>Bảng điểm theo lớp; trung bình chỉ tính các bài đã có điểm được phép xem, quy về thang 10.</summary>
    public async Task<StudentGradesViewModel> GetGradesAsync(int studentId, int? classId, string? search)
    {
        var rows = await _submissions.ListForStudentAsync(studentId);
        var keyword = search?.Trim();
        var all = rows.Select(ToItem).ToList();
        // Lọc theo lớp + từ khóa (tên bài / tên môn).
        var visible = all
            .Where(i => classId is not > 0 || i.Row.ClassId == classId)
            .Where(i => string.IsNullOrEmpty(keyword)
                        || i.Row.Title.Contains(keyword, StringComparison.CurrentCultureIgnoreCase)
                        || i.Row.SubjectName.Contains(keyword, StringComparison.CurrentCultureIgnoreCase))
            .ToList();

        // NHÓM THEO LỚP: mỗi nhóm có điểm TB thang 10 của lớp đó + danh sách bài sắp theo hạn nộp.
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
            // Điểm TB chung (tất cả lớp, thang 10) - thẻ thống kê đầu trang.
            OverallAverage10 = Average10(all),
            // Số bài đã có điểm (được xem) / tổng số bài.
            ScoredCount = all.Count(i => i.VisibleScore != null),
            TotalCount = all.Count,
            // Tổng tín chỉ các môn đang học.
            Credits = await _submissions.GetActiveCreditsAsync(studentId)
        };
    }

    // ---------------- TẢI LẠI FILE MÌNH ĐÃ NỘP ----------------
    public async Task<StoredFile?> OpenOwnFileAsync(int studentId, int assignmentId)
    {
        // Tìm theo (assignmentId, studentId đang đăng nhập) -> chỉ mở được bài của CHÍNH MÌNH.
        var submission = await _submissions.FindAsync(assignmentId, studentId);
        if (submission?.SubmitFilePath == null) return null;
        var stream = _files.OpenRead(submission.SubmitFilePath);
        // Tên hiển thị khi tải về (bỏ phần mã ngẫu nhiên trong tên file lưu trữ).
        var name = StoredFileName.Display(submission.SubmitFilePath);
        return stream == null ? null : new StoredFile(stream, name, StoredFileName.ContentType(name));
    }

    // ---------------- TẢI BÀI ĐÃ ĐƯỢC VẼ CHẤM ----------------
    /// <summary>Bản PDF giảng viên đã vẽ chấm; chỉ tải được khi điểm đã được phép xem (đã công bố).</summary>
    public async Task<StoredFile?> OpenGradedFileAsync(int studentId, int assignmentId)
    {
        // Dùng lại GetDetailAsync: nếu chưa công bố điểm thì GradedFilePath đã bị gán null ở đó -> không tải được.
        var detail = await GetDetailAsync(studentId, assignmentId);
        var graded = detail?.Submission?.GradedFilePath;
        if (graded == null) return null;
        var stream = _files.OpenRead(graded);
        return stream == null ? null : new StoredFile(stream, detail!.Submission!.GradedFileName!, "application/pdf");
    }

    // Hàm phụ: ĐIỀU KIỆN ĐƯỢC NỘP BÀI - bài tồn tại, SV đang học lớp (Enrollment Active), chưa quá hạn.
    private async Task<(AssignmentDetailDto? Detail, CourseworkResult? Error)> CheckCanSubmitAsync(int studentId, int assignmentId)
    {
        var detail = await _assignments.GetDetailAsync(assignmentId);
        if (detail == null) return (null, CourseworkResult.NotFound("Không tìm thấy bài tập."));
        if (!await _assignments.IsActiveStudentAsync(studentId, detail.ClassId))
            return (null, CourseworkResult.Forbidden("Bạn không còn học lớp của bài tập này."));
        // Kiểm tra hạn nộp ở SERVER (không tin giao diện) -> quá hạn thì chặn.
        if (detail.Deadline <= _clock.Now) return (null, CourseworkResult.Closed("Đã hết hạn nộp bài."));
        return (detail with { IsOpen = true }, null);
    }

    // Đổi 1 dòng DB -> item hiển thị: (dòng, còn hạn?, điểm có được xem?).
    private StudentAssignmentItem ToItem(StudentAssignmentRowDto row) =>
        new(row, row.Deadline > _clock.Now,
            row.Score != null && (AssignmentTypes.IsQuiz(row.Type) || row.GradesPublishedAt != null));

    // TÍNH ĐIỂM TRUNG BÌNH THANG 10: mỗi bài quy đổi = điểm × 10 / thang điểm của bài, rồi lấy trung bình, làm tròn 2 số.
    // Vd: 7.5/10 -> 7.5 ; 40/50 -> 8.0 ; TB = 7.75. Chỉ tính bài đã có điểm và được phép xem.
    private static double? Average10(IEnumerable<StudentAssignmentItem> items)
    {
        var scores = items.Where(i => i.VisibleScore != null && i.Row.MaxScore > 0)
            .Select(i => i.VisibleScore!.Value * 10 / i.Row.MaxScore)
            .ToList();
        return scores.Count == 0 ? null : Math.Round(scores.Average(), 2);
    }
}
