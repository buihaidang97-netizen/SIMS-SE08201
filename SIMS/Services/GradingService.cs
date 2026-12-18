// dùng các interface (IGradingService, IAssignmentRepository, ISubmissionRepository, IFileStorage...)
using SIMS.Interfaces;
// dùng các model (ViewModel, DTO, CourseworkResult...)
using SIMS.Models;
// dùng Strategy pattern (IAssignmentGrader, GradingInput, GradeOutcome)
using SIMS.Patterns.Strategy;

// khai báo namespace service
namespace SIMS.Services;

// ============================================================================
// [SERVICE CHẤM ĐIỂM]  - được GradingController (GV) và SubmissionService (SV nộp quiz) gọi.
// *** ĐÂY LÀ NƠI DÙNG DESIGN PATTERN STRATEGY ***  (hàm Grade ở dưới)
// Tính năng / hàm chính:
//   - Grade                  : chọn "chiến lược chấm" (EssayGrader / QuizGrader) theo loại bài -> STRATEGY PATTERN
//   - GetBoardAsync          : BẢNG CHẤM (sĩ số, đã nộp, chưa nộp, chờ chấm, đã chấm) + lọc + tìm SV
//   - GetSubmissionAsync     : dữ liệu trang chấm 1 bài (+ nút SV trước / SV tiếp)
//   - GradeAsync             : LƯU ĐIỂM + NHẬN XÉT + ghép các trang VẼ CHẤM thành PDF
//   - PublishAsync           : CÔNG BỐ ĐIỂM (ghi GradesPublishedAt)
//   - OpenSubmissionFileAsync: GV tải file gốc SV nộp
//   - OpenGradedFileAsync    : GV tải bản PDF đã vẽ chấm
//   - ReadPagesAsync/IsImage : kiểm tra ảnh trang chấm gửi lên (<= 60 trang, <= 4MB/trang, đúng chữ ký JPEG/PNG)
// ============================================================================
// cài đặt interface IGradingService (controller chỉ biết interface, không biết class này)
public class GradingService : IGradingService
{
    // Thư mục lưu PDF đã vẽ chấm: App_Data/uploads/graded/
    private const string GradedFolder = "graded";
    // Giới hạn số trang vẽ chấm và dung lượng mỗi trang (chống upload quá lớn làm treo server).
    public const int MaxAnnotatedPages = 60;
    // mỗi trang tối đa 4MB
    public const long MaxPageBytes = 4 * 1024 * 1024;

    // DANH SÁCH CÁC CHIẾN LƯỢC CHẤM (Strategy). DI inject TẤT CẢ class đã đăng ký IAssignmentGrader
    // trong Program.cs (EssayGrader, QuizGrader) vào đây dưới dạng IEnumerable.
    private readonly IReadOnlyList<IAssignmentGrader> _graders;
    // repository đọc/ghi bài tập và câu hỏi
    private readonly IAssignmentRepository _assignments;
    // repository đọc/ghi bài nộp
    private readonly ISubmissionRepository _submissions;
    // nơi lưu, đọc, xóa file trên máy chủ
    private readonly IFileStorage _files;
    // đồng hồ lấy giờ hiện tại theo giờ Việt Nam
    private readonly AssignmentClock _clock;
    // Dùng để ghép các ảnh trang đã vẽ chấm thành 1 file PDF (QuestPDF).
    private readonly IAnnotatedPdfBuilder _pdfBuilder;

    // Constructor Injection: ASP.NET tự truyền các đối tượng đã đăng ký trong Program.cs vào đây
    public GradingService(IEnumerable<IAssignmentGrader> graders, IAssignmentRepository assignments,
        ISubmissionRepository submissions, IFileStorage files, AssignmentClock clock, IAnnotatedPdfBuilder pdfBuilder)
    {
        // lưu bộ ghép PDF
        _pdfBuilder = pdfBuilder;
        // lưu danh sách cách chấm (đổi sang List để duyệt nhiều lần)
        _graders = graders.ToList();
        // lưu repository bài tập
        _assignments = assignments;
        // lưu repository bài nộp
        _submissions = submissions;
        // lưu nơi lưu file
        _files = files;
        // lưu đồng hồ
        _clock = clock;
    }

    // ======================== STRATEGY PATTERN - CHỌN CÁCH CHẤM ========================
    /// <summary>
    /// Strategy: chọn grader có AssignmentType trùng loại bài (không phân biệt hoa thường) rồi giao việc chấm cho nó.
    /// Service không biết chi tiết cách chấm từng loại, nên thêm loại bài mới không phải sửa hàm này.
    /// </summary>
    // - Loại "Essay" -> EssayGrader (lấy điểm GV nhập, kiểm tra 0..MaxScore)
    // - Loại "Quiz"  -> QuizGrader  (điểm = số câu đúng × thang điểm / số câu)
    // - Loại khác    -> ném NotSupportedException.
    // Thêm loại bài mới = viết thêm 1 class grader + 1 dòng đăng ký DI -> KHÔNG sửa code cũ (nguyên tắc Open/Closed - OCP).
    public GradeOutcome Grade(string assignmentType, GradingInput input)
    {
        // tìm grader đầu tiên có loại bài trùng với loại bài cần chấm
        var grader = _graders.FirstOrDefault(g => string.Equals(g.AssignmentType, assignmentType?.Trim(), StringComparison.OrdinalIgnoreCase))
                     // không có grader nào phù hợp thì ném lỗi
                     ?? throw new NotSupportedException($"Chưa có cách chấm cho loại bài '{assignmentType}'.");
        // Ủy quyền việc chấm cho grader cụ thể (đa hình qua interface IAssignmentGrader).
        return grader.Grade(input);
    }

    // ======================== BẢNG CHẤM BÀI ========================
    /// <summary>Bảng chấm của giảng viên phụ trách: sĩ số, đã nộp/chưa nộp/chờ chấm; lọc theo trạng thái và tìm theo tên/mã/email.</summary>
    public async Task<GradingBoardViewModel?> GetBoardAsync(int teacherId, int assignmentId, string? filter, string? search)
    {
        // Chỉ GV phụ trách lớp mới mở được bảng chấm.
        var assignment = await GetOwnedAsync(teacherId, assignmentId);
        // không có quyền hoặc không có bài tập thì trả null (controller trả 404)
        if (assignment == null) return null;

        // Mỗi dòng = 1 SV của lớp (kể cả SV chưa nộp -> LEFT JOIN với submissions trong repository).
        var rows = await _submissions.GetGradingRowsAsync(assignmentId, assignment.ClassId);
        // Bộ lọc chỉ nhận giá trị hợp lệ (Đã nộp / Chưa nộp / Chờ chấm), giá trị lạ -> "Tất cả".
        var normalizedFilter = filter is GradingBoardViewModel.FilterSubmitted or GradingBoardViewModel.FilterMissing or GradingBoardViewModel.FilterWaiting
            ? filter : GradingBoardViewModel.FilterAll;
        // bỏ khoảng trắng thừa ở từ khóa tìm kiếm
        var keyword = search?.Trim();

        // lọc danh sách sinh viên theo trạng thái
        var visible = rows.Where(r => normalizedFilter switch
            {
                GradingBoardViewModel.FilterSubmitted => r.HasSubmitted,   // đã nộp
                GradingBoardViewModel.FilterMissing => !r.HasSubmitted,    // chưa nộp
                GradingBoardViewModel.FilterWaiting => r.IsWaiting,        // đã nộp nhưng chưa chấm
                _ => true                                                  // tất cả
            })
            // Tìm theo họ tên, mã SV hoặc email.
            .Where(r => string.IsNullOrEmpty(keyword)
                        || r.FullName.Contains(keyword, StringComparison.CurrentCultureIgnoreCase)
                        || (r.StudentCode ?? "").Contains(keyword, StringComparison.OrdinalIgnoreCase)
                        || r.Email.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            // chuyển kết quả thành danh sách
            .ToList();

        // đóng gói dữ liệu để gửi sang view Views/Grading/Index.cshtml
        return new GradingBoardViewModel
        {
            // thông tin bài tập
            Assignment = assignment,
            // danh sách sinh viên sau khi lọc
            Rows = visible,
            // bộ lọc đang chọn
            Filter = normalizedFilter,
            // từ khóa đang tìm
            Search = keyword,
            // Các thẻ thống kê đầu trang (đếm trên toàn bộ lớp, không phụ thuộc bộ lọc).
            Total = rows.Count,
            // số sinh viên đã nộp
            Submitted = rows.Count(r => r.HasSubmitted),
            // số sinh viên chưa nộp
            Missing = rows.Count(r => !r.HasSubmitted),
            // số bài chờ chấm
            Waiting = rows.Count(r => r.IsWaiting),
            // số bài đã chấm
            Graded = rows.Count(r => r.IsGraded)
        };
    }

    // ======================== DỮ LIỆU TRANG CHẤM 1 BÀI ========================
    /// <summary>Chi tiết một bài nộp để chấm: quiz kèm bài làm/đáp án, nút sinh viên trước/sau trong danh sách đã nộp.</summary>
    public async Task<GradeSubmissionViewModel?> GetSubmissionAsync(int teacherId, int submissionId)
    {
        // lấy thông tin bài nộp
        var submission = await _submissions.GetInfoAsync(submissionId);
        // không có bài nộp thì trả null
        if (submission == null) return null;
        // kiểm tra giảng viên có phụ trách lớp của bài này không
        var assignment = await GetOwnedAsync(teacherId, submission.AssignmentId);
        // không có quyền thì trả null
        if (assignment == null) return null;

        // Bài quiz: hiện bài làm của SV kèm đúng/sai và đáp án (reveal: true vì người xem là GV).
        IReadOnlyList<QuizQuestionViewModel> review = [];
        // chỉ bài trắc nghiệm mới cần phần xem lại câu hỏi
        if (assignment.IsQuiz)
        {
            // lấy danh sách câu hỏi của bài
            var questions = await _assignments.GetQuestionsAsync(assignment.AssignmentId);
            // lấy câu trả lời của sinh viên
            var answers = QuizMapper.Answers(await _submissions.GetDetailsAsync(submissionId));
            // chấm lại để biết câu nào đúng, câu nào sai (không có câu hỏi thì bỏ qua)
            var correctness = questions.Count == 0 ? null
                : Grade(assignment.Type, new GradingInput(assignment.MaxScore, Questions: QuizMapper.Keys(questions), Answers: answers)).Correctness;
            // đổi sang dữ liệu hiển thị (tô xanh câu đúng, đỏ câu sai, hiện đáp án)
            review = QuizMapper.ToViewModels(questions, answers, correctness, reveal: true);
        }

        // NÚT "SV TRƯỚC / SV TIẾP": lấy danh sách Id bài đã nộp theo thứ tự trên bảng chấm, tìm vị trí bài hiện tại.
        var submittedIds = (await _submissions.GetGradingRowsAsync(assignment.AssignmentId, assignment.ClassId))
            .Where(r => r.SubmissionId.HasValue).Select(r => r.SubmissionId!.Value).ToList();
        // vị trí của bài đang xem trong danh sách (-1 nếu không có)
        var index = submittedIds.IndexOf(submissionId);

        // đóng gói dữ liệu để gửi sang view Views/Grading/Submission.cshtml
        return new GradeSubmissionViewModel
        {
            // thông tin bài tập
            Assignment = assignment,
            // thông tin bài nộp
            Submission = submission,
            // phần xem lại bài quiz (rỗng nếu là tự luận)
            Review = review,
            // mã bài nộp liền trước (null nếu đang ở bài đầu tiên)
            PreviousSubmissionId = index > 0 ? submittedIds[index - 1] : null,
            // mã bài nộp liền sau (null nếu đang ở bài cuối cùng)
            NextSubmissionId = index >= 0 && index < submittedIds.Count - 1 ? submittedIds[index + 1] : null,
            // Điền sẵn điểm + nhận xét cũ (nếu đã chấm) vào form.
            Form = new GradeFormViewModel { SubmissionId = submissionId, Score = submission.Score, Feedback = submission.Feedback }
        };
    }

    // ======================== LƯU ĐIỂM (CHẤM BÀI) ========================
    /// <summary>
    /// Chấm một bài nộp bằng grader theo loại bài: tự luận dùng điểm giảng viên nhập, quiz chấm lại từ câu trả lời đã lưu
    /// (điểm nhập tay bị bỏ qua). Lưu điểm, nhận xét và thời điểm chấm.
    /// Bài tự luận có thể kèm các trang đã vẽ chấm: ghép thành PDF "bài đã chấm" thay bản cũ; removeAnnotation thì gỡ bản đã chấm.
    /// </summary>
    public async Task<CourseworkResult> GradeAsync(int teacherId, int submissionId, double? score, string? feedback,
        IReadOnlyList<UploadedFile>? annotatedPages = null, bool removeAnnotation = false)
    {
        // BƯỚC 1 - Tìm bài nộp + kiểm tra GV phụ trách lớp.
        var submission = await _submissions.FindByIdAsync(submissionId);
        // không có bài nộp thì báo không tìm thấy
        if (submission == null) return CourseworkResult.NotFound("Không tìm thấy bài nộp.");
        // kiểm tra giảng viên có dạy lớp của bài tập này không
        var assignment = await GetOwnedAsync(teacherId, submission.AssignmentId);
        // không dạy lớp đó thì không được chấm
        if (assignment == null) return CourseworkResult.Forbidden("Bạn không phụ trách lớp của bài tập này.");

        // BƯỚC 2 - Nhận xét tối đa 2000 ký tự.
        // nhận xét rỗng thì lưu null, có nội dung thì bỏ khoảng trắng thừa
        var note = string.IsNullOrWhiteSpace(feedback) ? null : feedback.Trim();
        // nhận xét quá dài thì báo lỗi
        if (note?.Length > 2000) return CourseworkResult.Invalid("Nhận xét tối đa 2000 ký tự.");

        // BƯỚC 3 - Có ảnh vẽ chấm gửi lên -> chỉ chấp nhận với bài tự luận có file PDF; kiểm tra từng ảnh.
        List<byte[]>? pages = null;
        // có ít nhất 1 ảnh trang được gửi lên
        if (annotatedPages is { Count: > 0 })
        {
            // bài quiz hoặc bài không có file PDF thì không vẽ chấm được
            if (assignment.IsQuiz || submission.SubmitFilePath == null)
                // báo lỗi
                return CourseworkResult.Invalid("Chỉ vẽ chấm được trên bài tự luận có file PDF.");
            // đọc và kiểm tra từng ảnh (số trang, dung lượng, đúng định dạng ảnh)
            (pages, var pageError) = await ReadPagesAsync(annotatedPages);
            // có ảnh không hợp lệ thì báo lỗi
            if (pageError != null) return CourseworkResult.Invalid(pageError);
        }

        // BƯỚC 4 - Chuẩn bị dữ liệu chấm (GradingInput).
        // Tự luận: dùng ManualScore (điểm GV nhập).
        var input = new GradingInput(assignment.MaxScore, ManualScore: score);
        // nếu là bài trắc nghiệm
        if (assignment.IsQuiz)
        {
            // Quiz: bỏ qua điểm nhập tay, chấm lại từ đáp án + câu trả lời đã lưu.
            var questions = await _assignments.GetQuestionsAsync(assignment.AssignmentId);
            // "with": tạo bản sao của input và thay thêm câu hỏi + câu trả lời
            input = input with
            {
                // đáp án đúng của từng câu
                Questions = QuizMapper.Keys(questions),
                // câu trả lời của sinh viên
                Answers = QuizMapper.Answers(await _submissions.GetDetailsAsync(submissionId))
            };
        }

        // BƯỚC 5 - CHẤM qua Strategy. EssayGrader ném ArgumentException khi chưa nhập điểm hoặc điểm ngoài 0..MaxScore;
        // QuizGrader ném InvalidOperationException khi bài chưa có câu hỏi -> đổi thành thông báo lỗi cho GV.
        GradeOutcome outcome;
        try
        {
            // gọi hàm Grade ở trên -> tự chọn EssayGrader hoặc QuizGrader
            outcome = Grade(assignment.Type, input);
        }
        // lỗi điểm tự luận (chưa nhập điểm hoặc ngoài thang điểm)
        catch (ArgumentException ex)
        {
            // trả câu báo lỗi tiếng Việt cho giảng viên
            return CourseworkResult.Invalid(FirstLine(ex.Message));
        }
        // lỗi bài quiz chưa có câu hỏi
        catch (InvalidOperationException ex)
        {
            // trả câu báo lỗi cho giảng viên
            return CourseworkResult.Invalid(ex.Message);
        }

        // BƯỚC 6 - Xử lý bản VẼ CHẤM.
        // giữ đường dẫn bản chấm cũ để xóa sau khi lưu thành công
        var oldGraded = submission.GradedCanvasPath;
        // đường dẫn bản chấm mới (nếu có)
        string? newGraded = null;
        // có ảnh vẽ chấm mới
        if (pages != null)
        {
            // Ghép các ảnh trang thành 1 PDF (AnnotatedPdfBuilder dùng QuestPDF) rồi lưu vào uploads/graded/.
            using var pdf = new MemoryStream(_pdfBuilder.Build(pages));
            // lưu file PDF lên máy chủ, nhận lại đường dẫn
            newGraded = await _files.SaveAsync(GradedFolder, new UploadedFile("bai-da-cham.pdf", pdf.Length, pdf));
            // gắn đường dẫn bản chấm mới vào bài nộp
            submission.GradedCanvasPath = newGraded;
        }
        // không có ảnh mới nhưng GV chọn gỡ bản chấm
        else if (removeAnnotation)
        {
            // GV tick "Gỡ bản đã vẽ chấm".
            submission.GradedCanvasPath = null;
        }

        // BƯỚC 7 - Ghi điểm, nhận xét, thời điểm chấm và lưu DB.
        // ghi điểm sau khi chấm
        submission.Score = outcome.Score;
        // ghi nhận xét
        submission.Feedback = note;
        // ghi thời điểm chấm
        submission.GradedAt = _clock.Now;
        try
        {
            // lưu thay đổi xuống cơ sở dữ liệu
            await _submissions.SaveChangesAsync();
        }
        catch
        {
            // Lưu DB lỗi -> xóa file PDF chấm vừa tạo.
            _files.Delete(newGraded);
            // ném lại lỗi cho tầng trên xử lý
            throw;
        }
        // Lưu thành công rồi mới xóa bản chấm cũ (nếu đã thay hoặc gỡ).
        if (oldGraded != null && oldGraded != submission.GradedCanvasPath) _files.Delete(oldGraded);

        // Thông báo: quiz -> "x/y câu đúng"; tự luận -> "Đã lưu điểm a/b".
        var message = outcome.QuestionCount is { } total
            ? $"Đã chấm tự động: {outcome.CorrectCount}/{total} câu đúng, {outcome.Score:0.##}/{assignment.MaxScore:0.##} điểm."
            : $"Đã lưu điểm {outcome.Score:0.##}/{assignment.MaxScore:0.##}.";
        // trả kết quả thành công kèm câu thông báo
        return CourseworkResult.Ok(submissionId, message);
    }

    // ======================== CÔNG BỐ ĐIỂM ========================
    /// <summary>Công bố điểm cả lớp: từ lúc này sinh viên thấy điểm và nhận xét bài tự luận (quiz luôn thấy ngay).</summary>
    public async Task<CourseworkResult> PublishAsync(int teacherId, int assignmentId)
    {
        // kiểm tra giảng viên có phụ trách lớp của bài tập không
        var detail = await GetOwnedAsync(teacherId, assignmentId);
        // không có quyền hoặc không có bài tập thì báo không tìm thấy
        if (detail == null) return CourseworkResult.NotFound("Không tìm thấy bài tập trong lớp bạn phụ trách.");
        // Đã công bố rồi thì không ghi lại thời điểm.
        if (detail.GradesPublishedAt != null) return CourseworkResult.Ok(assignmentId, "Điểm của bài này đã được công bố trước đó.");

        // lấy entity bài tập để cập nhật
        var assignment = await _assignments.FindAsync(assignmentId);
        // không có bài tập thì báo không tìm thấy
        if (assignment == null) return CourseworkResult.NotFound();
        // Ghi thời điểm công bố -> SubmissionService dựa vào cột này để quyết định SV có được xem điểm tự luận không.
        assignment.GradesPublishedAt = _clock.Now;
        // lưu thay đổi xuống cơ sở dữ liệu
        await _assignments.SaveChangesAsync();
        // trả kết quả thành công
        return CourseworkResult.Ok(assignmentId, "Đã công bố điểm cho cả lớp.");
    }

    // ---------------- GV TẢI FILE GỐC SV NỘP ----------------
    public async Task<StoredFile?> OpenSubmissionFileAsync(int teacherId, int submissionId)
    {
        // lấy thông tin bài nộp
        var submission = await _submissions.GetInfoAsync(submissionId);
        // Không có file hoặc GV không phụ trách lớp -> null (controller báo lỗi).
        if (submission?.SubmitFilePath == null || await GetOwnedAsync(teacherId, submission.AssignmentId) == null) return null;
        // mở file trên máy chủ để đọc
        var stream = _files.OpenRead(submission.SubmitFilePath);
        // file đã mất thì trả null, còn thì trả file kèm tên và kiểu file để tải về
        return stream == null ? null : new StoredFile(stream, submission.FileName!, StoredFileName.ContentType(submission.FileName));
    }

    // ---------------- GV TẢI BẢN ĐÃ VẼ CHẤM ----------------
    /// <summary>Bản PDF đã vẽ chấm của bài nộp (giảng viên phụ trách xem lại).</summary>
    public async Task<StoredFile?> OpenGradedFileAsync(int teacherId, int submissionId)
    {
        // lấy thông tin bài nộp
        var submission = await _submissions.GetInfoAsync(submissionId);
        // chưa có bản chấm hoặc GV không phụ trách lớp thì trả null
        if (submission?.GradedFilePath == null || await GetOwnedAsync(teacherId, submission.AssignmentId) == null) return null;
        // mở file bản chấm trên máy chủ
        var stream = _files.OpenRead(submission.GradedFilePath);
        // file đã mất thì trả null, còn thì trả file PDF để tải về
        return stream == null ? null : new StoredFile(stream, submission.GradedFileName!, "application/pdf");
    }

    // ---------------- KIỂM TRA ẢNH TRANG VẼ CHẤM ----------------
    /// <summary>Đọc các trang ảnh gửi từ trình duyệt: tối đa 60 trang, mỗi trang ≤ 4MB, phải là JPEG hoặc PNG thật.</summary>
    private static async Task<(List<byte[]>? Pages, string? Error)> ReadPagesAsync(IReadOnlyList<UploadedFile> files)
    {
        // quá 60 trang thì báo lỗi
        if (files.Count > MaxAnnotatedPages) return (null, $"Bài chấm tối đa {MaxAnnotatedPages} trang.");
        // danh sách ảnh đã đọc (mỗi ảnh là 1 mảng byte)
        var pages = new List<byte[]>(files.Count);
        // duyệt từng ảnh gửi lên
        foreach (var file in files)
        {
            // ảnh rỗng hoặc lớn hơn 4MB thì báo lỗi
            if (file.Length <= 0 || file.Length > MaxPageBytes) return (null, "Mỗi trang bài chấm phải nhỏ hơn 4MB.");
            // Đọc toàn bộ ảnh vào mảng byte.
            using var copy = new MemoryStream();
            // chép nội dung ảnh vào bộ nhớ
            await file.Content.CopyToAsync(copy);
            // đổi sang mảng byte
            var bytes = copy.ToArray();
            // Kiểm tra lại kích thước thật + chữ ký file (không tin tên/ContentType do trình duyệt gửi).
            if (bytes.Length > MaxPageBytes || !IsImage(bytes)) return (null, "Trang bài chấm không phải ảnh hợp lệ.");
            // ảnh hợp lệ thì thêm vào danh sách
            pages.Add(bytes);
        }
        // trả danh sách ảnh, không có lỗi
        return (pages, null);
    }

    // Kiểm tra "magic bytes": JPEG bắt đầu bằng FF D8 FF, PNG bắt đầu bằng 89 50 4E 47 ("\x89PNG").
    private static bool IsImage(byte[] bytes) =>
        bytes is [0xFF, 0xD8, 0xFF, ..] || bytes is [0x89, 0x50, 0x4E, 0x47, ..];

    // Hàm phụ PHÂN QUYỀN: trả về bài tập nếu GV đang phụ trách lớp của bài, ngược lại null.
    private async Task<AssignmentDetailDto?> GetOwnedAsync(int teacherId, int assignmentId)
    {
        // lấy thông tin chi tiết bài tập
        var assignment = await _assignments.GetDetailAsync(assignmentId);
        // có bài tập và đúng giảng viên phụ trách thì trả về (kèm trạng thái còn hạn nộp hay không)
        return assignment != null && assignment.TeacherId == teacherId
            ? assignment with { IsOpen = assignment.Deadline > _clock.Now }
            // không đúng giảng viên thì trả null
            : null;
    }

    // ArgumentException thêm "(Parameter 'x')" vào Message; chỉ giữ câu tiếng Việt.
    private static string FirstLine(string message)
    {
        // tìm vị trí đoạn " (Parameter" trong câu báo lỗi
        var index = message.IndexOf(" (Parameter", StringComparison.Ordinal);
        // có thì cắt bỏ phần đó, không có thì giữ nguyên câu
        return index > 0 ? message[..index] : message;
    }
}
