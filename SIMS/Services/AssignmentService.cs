// dùng các interface
using SIMS.Interfaces;
// dùng các model, view model
using SIMS.Models;
// dùng các entity
using SIMS.SimsDB.Entities;

// khai báo namespace service
namespace SIMS.Services;

// xử lý nghiệp vụ bài tập: danh sách, chi tiết, tạo, sửa, xóa, tải file đề
public class AssignmentService : IAssignmentService
{
    // tên thư mục lưu file đề bài tập
    private const string AttachmentFolder = "assignments";

    // đọc/ghi dữ liệu bài tập trong cơ sở dữ liệu
    private readonly IAssignmentRepository _assignments;
    // lưu, xóa, mở file trên máy chủ
    private readonly IFileStorage _files;
    // gửi thông báo bài tập mới cho sinh viên
    private readonly IAssignmentNotificationService _notifications;
    // lấy giờ hiện tại
    private readonly AssignmentClock _clock;
    // ghi log cảnh báo
    private readonly ILogger<AssignmentService> _logger;

    // hàm khởi tạo nhận các service cần dùng
    public AssignmentService(IAssignmentRepository assignments, IFileStorage files,
        // nhận service thông báo, đồng hồ, log
        IAssignmentNotificationService notifications, AssignmentClock clock, ILogger<AssignmentService> logger)
    {
        // lưu repository bài tập
        _assignments = assignments;
        // lưu service file
        _files = files;
        // lưu service thông báo
        _notifications = notifications;
        // lưu đồng hồ
        _clock = clock;
        // lưu log
        _logger = logger;
    }

    // lấy dữ liệu trang danh sách bài tập
    public async Task<AssignmentIndexViewModel> GetIndexAsync(int actorId, bool isAdmin, AssignmentFilter filter)
    {
        // admin xem tất cả, giảng viên chỉ xem lớp mình
        int? scope = isAdmin ? null : actorId;
        // lấy giờ hiện tại
        var now = _clock.Now;
        // lấy danh sách bài tập theo bộ lọc
        var items = await _assignments.ListAsync(scope, filter);
        // trả về dữ liệu cho trang danh sách
        return new AssignmentIndexViewModel
        {
            // giữ bộ lọc đang chọn
            Filter = filter,
            // đánh dấu bài tập còn hạn hay đã đóng
            Items = items.Select(i => i with { IsOpen = i.Deadline > now }).ToList(),
            // lấy danh sách lớp cho ô lọc lớp
            Classes = await _assignments.GetClassOptionsAsync(scope),
            // chỉ giảng viên được tạo, sửa, xóa
            CanManage = !isAdmin
        };
    }

    // lấy danh sách lớp giảng viên đang dạy
    public async Task<IReadOnlyList<CourseClassOptionDto>> GetTeacherClassesAsync(int teacherId) =>
        // lấy lớp theo giảng viên
        await _assignments.GetClassOptionsAsync(teacherId);

    // lấy dữ liệu form sửa bài tập
    public async Task<AssignmentFormViewModel?> GetEditFormAsync(int teacherId, int assignmentId)
    {
        // lấy chi tiết bài tập
        var detail = await _assignments.GetDetailAsync(assignmentId);
        // không có bài hoặc không phải lớp của giảng viên thì trả về null
        if (detail == null || detail.TeacherId != teacherId) return null;

        // lấy danh sách câu hỏi của bài tập
        var questions = await _assignments.GetQuestionsAsync(assignmentId);
        // đổ dữ liệu bài tập cũ vào form
        return new AssignmentFormViewModel
        {
            // mã bài tập
            AssignmentId = detail.AssignmentId,
            // lớp
            ClassId = detail.ClassId,
            // tiêu đề
            Title = detail.Title,
            // loại bài
            Type = detail.Type,
            // hạn nộp
            Deadline = detail.Deadline,
            // thang điểm
            MaxScore = detail.MaxScore,
            // mô tả
            Description = detail.Description,
            // cho xem đáp án
            ShowAnswers = detail.ShowAnswers,
            // đổ danh sách câu hỏi cũ vào form
            Questions = questions.Select(q => new QuestionFormViewModel
            {
                // nội dung câu hỏi
                Content = q.Content,
                // loại câu hỏi
                QuestionType = q.QuestionType,
                // phương án A
                OptionA = q.OptionA,
                // phương án B
                OptionB = q.OptionB,
                // phương án C
                OptionC = q.OptionC,
                // phương án D
                OptionD = q.OptionD,
                // đáp án đúng
                CorrectAnswer = q.CorrectAnswer,
                // đáp án điền khuyết
                CorrectText = q.CorrectText,
                // giải thích
                Explanation = q.Explanation
            }).ToList(),
            // danh sách lớp cho ô chọn lớp
            Classes = await _assignments.GetClassOptionsAsync(teacherId),
            // bài tập đã có sinh viên nộp chưa
            HasSubmissions = await _assignments.HasSubmissionsAsync(assignmentId),
            // tên file đề hiện tại
            CurrentAttachmentName = detail.AttachmentName
        };
    }

    // lấy dữ liệu trang chi tiết bài tập
    public async Task<AssignmentDetailsViewModel?> GetDetailsAsync(int actorId, bool isAdmin, int assignmentId)
    {
        // lấy chi tiết bài tập
        var detail = await _assignments.GetDetailAsync(assignmentId);
        // không có bài hoặc giảng viên không dạy lớp này thì trả về null
        if (detail == null || (!isAdmin && detail.TeacherId != actorId)) return null;

        // bài trắc nghiệm thì lấy danh sách câu hỏi
        var questions = detail.IsQuiz ? await _assignments.GetQuestionsAsync(assignmentId) : [];
        // trả về dữ liệu cho trang chi tiết
        return new AssignmentDetailsViewModel
        {
            // thông tin bài tập kèm trạng thái còn hạn
            Assignment = detail with { IsOpen = detail.Deadline > _clock.Now },
            // thống kê sĩ số, đã nộp, đã chấm
            Counts = await _assignments.GetCountsAsync(assignmentId, detail.ClassId),
            // danh sách câu hỏi kèm đáp án
            Questions = QuizMapper.ToViewModels(questions, reveal: true),
            // chỉ giảng viên được sửa, xóa, chấm
            CanManage = !isAdmin
        };
    }

    // tạo bài tập mới và gửi thông báo cho sinh viên
    public async Task<CourseworkResult> CreateAsync(int teacherId, AssignmentSaveRequest request, UploadedFile? attachment,
        // nhận tín hiệu hủy yêu cầu
        CancellationToken cancellationToken = default)
    {
        // kiểm tra lớp tồn tại và giảng viên có dạy lớp này
        var owner = await CheckClassAsync(teacherId, request.ClassId);
        // lớp không hợp lệ thì trả lỗi
        if (owner != null) return owner;

        // lấy hạn nộp
        var deadline = request.Deadline;
        // chưa chọn hạn nộp thì báo lỗi
        if (deadline == null) return CourseworkResult.Invalid("Chọn hạn nộp.");
        // hạn nộp ở quá khứ thì báo lỗi
        if (deadline.Value <= _clock.Now) return CourseworkResult.Invalid("Hạn nộp phải ở tương lai.");

        // kiểm tra tiêu đề, loại bài, thang điểm, câu hỏi
        var validation = ValidateFields(request, out var type, out var questions);
        // dữ liệu sai thì trả lỗi
        if (validation != null) return validation;

        // đường dẫn file đề (mặc định không có)
        string? attachmentPath = null;
        // có file đề và là bài tự luận
        if (attachment != null && type == AssignmentTypes.Essay)
        {
            // kiểm tra đuôi file và dung lượng file đề
            var fileError = CourseworkFileRules.Validate(attachment, CourseworkFileRules.AttachmentExtensions, CourseworkFileRules.AttachmentMaxBytes);
            // file không hợp lệ thì báo lỗi
            if (fileError != null) return CourseworkResult.Invalid(fileError);
            // lưu file đề lên máy chủ
            attachmentPath = await _files.SaveAsync(AttachmentFolder, attachment, cancellationToken);
        }

        // tạo bài tập mới
        var assignment = new Assignment
        {
            // lớp được giao bài
            ClassId = request.ClassId,
            // tiêu đề bài tập
            Title = request.Title!.Trim(),
            // loại bài tập
            Type = type,
            // mô tả đề bài
            Description = Clean(request.Description),
            // hạn nộp (bỏ phần giây)
            Deadline = TrimSeconds(deadline.Value),
            // thang điểm
            MaxScore = request.MaxScore,
            // cho xem đáp án (chỉ bài trắc nghiệm)
            ShowAnswers = type == AssignmentTypes.Quiz && request.ShowAnswers,
            // đường dẫn file đề
            AttachmentPath = attachmentPath,
            // thời điểm tạo
            CreatedAt = _clock.Now
        };

        // thử lưu bài tập
        try
        {
            // lưu bài tập và câu hỏi vào cơ sở dữ liệu
            await _assignments.AddAsync(assignment, questions);
        }
        // lưu lỗi
        catch
        {
            // xóa file đề vừa lưu
            _files.Delete(attachmentPath);
            // báo lỗi tiếp ra ngoài
            throw;
        }

        // gửi thông báo bài tập mới cho sinh viên của lớp
        var notice = await _notifications.PublishCreatedAsync(teacherId, assignment.AssignmentId, cancellationToken);
        // gửi thông báo không thành công
        if (!notice.Succeeded)
        {
            // ghi log cảnh báo
            _logger.LogWarning("Thông báo bài tập {AssignmentId} không gửi được: {Code}", assignment.AssignmentId, notice.Code);
            // vẫn tạo bài tập nhưng hiện cảnh báo
            return CourseworkResult.Warn(assignment.AssignmentId,
                // nội dung cảnh báo
                $"Đã tạo bài tập nhưng chưa gửi được thông báo cho sinh viên ({notice.Code}).");
        }

        // tạo bài tập thành công
        return CourseworkResult.Ok(assignment.AssignmentId,
            // nội dung thông báo thành công
            $"Đã tạo bài tập và thông báo cho {notice.RecipientCount} sinh viên.");
    }

    // sửa bài tập
    public async Task<CourseworkResult> UpdateAsync(int teacherId, AssignmentSaveRequest request, UploadedFile? attachment)
    {
        // không có mã bài tập thì báo không tìm thấy
        if (request.AssignmentId is not { } id) return CourseworkResult.NotFound("Không tìm thấy bài tập.");
        // tìm bài tập theo mã
        var assignment = await _assignments.FindAsync(id);
        // không có bài tập thì báo không tìm thấy
        if (assignment == null) return CourseworkResult.NotFound("Không tìm thấy bài tập.");

        // kiểm tra giảng viên có dạy lớp hiện tại của bài
        var current = await CheckClassAsync(teacherId, assignment.ClassId);
        // không có quyền thì trả lỗi
        if (current != null) return current;

        // kiểm tra bài tập đã có sinh viên nộp chưa
        var hasSubmissions = await _assignments.HasSubmissionsAsync(id);
        // đã có bài nộp thì không cho đổi lớp
        if (hasSubmissions && request.ClassId != assignment.ClassId)
            // báo lỗi không đổi được lớp
            return CourseworkResult.Invalid("Bài tập đã có bài nộp nên không đổi được lớp.");
        // kiểm tra giảng viên có dạy lớp mới
        var target = await CheckClassAsync(teacherId, request.ClassId);
        // không có quyền thì trả lỗi
        if (target != null) return target;

        // chưa chọn hạn nộp thì báo lỗi
        if (request.Deadline == null) return CourseworkResult.Invalid("Chọn hạn nộp.");

        // đã có bài nộp thì giữ nguyên loại bài cũ
        var effective = hasSubmissions ? request with { Type = assignment.Type } : request;
        // kiểm tra tiêu đề, loại bài, thang điểm, câu hỏi
        var validation = ValidateFields(effective, out var type, out var questions, requireQuestions: !hasSubmissions);
        // dữ liệu sai thì trả lỗi
        if (validation != null) return validation;

        // đường dẫn file đề mới (mặc định không có)
        string? newPath = null;
        // có file đề mới và là bài tự luận
        if (attachment != null && type == AssignmentTypes.Essay)
        {
            // kiểm tra đuôi file và dung lượng file đề
            var fileError = CourseworkFileRules.Validate(attachment, CourseworkFileRules.AttachmentExtensions, CourseworkFileRules.AttachmentMaxBytes);
            // file không hợp lệ thì báo lỗi
            if (fileError != null) return CourseworkResult.Invalid(fileError);
            // lưu file đề mới lên máy chủ
            newPath = await _files.SaveAsync(AttachmentFolder, attachment);
        }

        // giữ đường dẫn file đề cũ
        var oldPath = assignment.AttachmentPath;
        // cập nhật lớp
        assignment.ClassId = request.ClassId;
        // cập nhật tiêu đề
        assignment.Title = request.Title!.Trim();
        // cập nhật loại bài
        assignment.Type = type;
        // cập nhật mô tả
        assignment.Description = Clean(request.Description);
        // cập nhật hạn nộp
        assignment.Deadline = TrimSeconds(request.Deadline.Value);
        // cập nhật thang điểm
        assignment.MaxScore = request.MaxScore;
        // cập nhật cho xem đáp án (chỉ bài trắc nghiệm)
        assignment.ShowAnswers = type == AssignmentTypes.Quiz && request.ShowAnswers;
        // có file mới thì thay file đề
        if (newPath != null) assignment.AttachmentPath = newPath;
        // chọn gỡ file hoặc đổi sang trắc nghiệm thì bỏ file đề
        else if (request.RemoveAttachment || type == AssignmentTypes.Quiz) assignment.AttachmentPath = null;

        // thử lưu thay đổi
        try
        {
            // lưu bài tập, thay câu hỏi nếu chưa có bài nộp
            await _assignments.UpdateAsync(assignment, hasSubmissions ? null : (type == AssignmentTypes.Quiz ? questions : []));
        }
        // lưu lỗi
        catch
        {
            // xóa file đề mới vừa lưu
            _files.Delete(newPath);
            // báo lỗi tiếp ra ngoài
            throw;
        }

        // đã thay file đề thì xóa file cũ
        if (oldPath != null && oldPath != assignment.AttachmentPath) _files.Delete(oldPath);
        // sửa bài tập thành công
        return CourseworkResult.Ok(id, hasSubmissions && AssignmentTypes.IsQuiz(type)
            // thông báo khi câu hỏi được giữ nguyên
            ? "Đã lưu bài tập. Câu hỏi được giữ nguyên vì đã có sinh viên nộp bài."
            // thông báo lưu thành công
            : "Đã lưu bài tập.");
    }

    // xóa bài tập
    public async Task<CourseworkResult> DeleteAsync(int teacherId, int assignmentId)
    {
        // tìm bài tập theo mã
        var assignment = await _assignments.FindAsync(assignmentId);
        // không có bài tập thì báo không tìm thấy
        if (assignment == null) return CourseworkResult.NotFound("Không tìm thấy bài tập.");

        // kiểm tra giảng viên có dạy lớp này
        var owner = await CheckClassAsync(teacherId, assignment.ClassId);
        // không có quyền thì trả lỗi
        if (owner != null) return owner;
        // đã có sinh viên nộp thì không cho xóa
        if (await _assignments.HasSubmissionsAsync(assignmentId))
            // báo lỗi không xóa được
            return CourseworkResult.Invalid("Bài tập đã có sinh viên nộp nên không xóa được. Bạn có thể sửa hạn nộp hoặc nội dung.");

        // giữ đường dẫn file đề
        var attachment = assignment.AttachmentPath;
        // giữ tiêu đề để hiện thông báo
        var title = assignment.Title;
        // xóa bài tập trong cơ sở dữ liệu
        await _assignments.DeleteAsync(assignment);
        // xóa file đề trên máy chủ
        _files.Delete(attachment);
        // xóa bài tập thành công
        return CourseworkResult.Ok(assignmentId, $"Đã xóa bài tập \"{title}\".");
    }

    // mở file đề bài tập để tải về
    public async Task<StoredFile?> OpenAttachmentAsync(int actorId, string role, int assignmentId)
    {
        // lấy chi tiết bài tập
        var detail = await _assignments.GetDetailAsync(assignmentId);
        // bài tập không có file đề thì trả về null
        if (detail?.AttachmentPath == null) return null;

        // kiểm tra quyền tải file theo vai trò
        var allowed = role switch
        {
            // admin luôn được tải
            Roles.Admin => true,
            // giảng viên chỉ tải bài của lớp mình
            Roles.Teacher => detail.TeacherId == actorId,
            // sinh viên chỉ tải khi đang học lớp đó
            Roles.Student => await _assignments.IsActiveStudentAsync(actorId, detail.ClassId),
            // vai trò khác không được tải
            _ => false
        };
        // không có quyền thì trả về null
        if (!allowed) return null;

        // mở file đề để đọc
        var stream = _files.OpenRead(detail.AttachmentPath);
        // không có file thì trả về null, có thì trả về file để tải
        return stream == null ? null : new StoredFile(stream, detail.AttachmentName!, StoredFileName.ContentType(detail.AttachmentName));
    }

    // kiểm tra lớp tồn tại và giảng viên có dạy lớp này
    private async Task<CourseworkResult?> CheckClassAsync(int teacherId, int classId)
    {
        // lấy thông tin lớp và giảng viên phụ trách
        var (exists, owner) = await _assignments.GetClassOwnerAsync(classId);
        // lớp không tồn tại thì báo lỗi
        if (!exists) return CourseworkResult.Invalid("Lớp học không tồn tại.");
        // đúng giảng viên phụ trách thì hợp lệ, không thì báo không có quyền
        return owner == teacherId ? null : CourseworkResult.Forbidden("Bạn chỉ được giao bài cho lớp mình phụ trách.");
    }

    // kiểm tra dữ liệu bài tập và chuyển câu hỏi để lưu
    internal static CourseworkResult? ValidateFields(AssignmentSaveRequest request, out string type, out List<Question> questions,
        // có bắt buộc kiểm tra câu hỏi không
        bool requireQuestions = true)
    {
        // khởi tạo danh sách câu hỏi rỗng
        questions = [];
        // lấy loại bài hợp lệ (tự luận hoặc trắc nghiệm)
        type = AssignmentTypes.All.FirstOrDefault(t => string.Equals(t, request.Type?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "";

        // lấy tiêu đề, bỏ khoảng trắng thừa
        var title = request.Title?.Trim();
        // chưa nhập tiêu đề thì báo lỗi
        if (string.IsNullOrEmpty(title)) return CourseworkResult.Invalid("Nhập tiêu đề bài tập.");
        // tiêu đề quá 200 ký tự thì báo lỗi
        if (title.Length > 200) return CourseworkResult.Invalid("Tiêu đề tối đa 200 ký tự.");
        // loại bài không hợp lệ thì báo lỗi
        if (type.Length == 0) return CourseworkResult.Invalid("Loại bài phải là Tự luận hoặc Trắc nghiệm.");
        // thang điểm không nằm trong khoảng 0 đến 1000
        if (double.IsNaN(request.MaxScore) || request.MaxScore <= 0 || request.MaxScore > 1000)
            // báo lỗi thang điểm
            return CourseworkResult.Invalid("Thang điểm phải lớn hơn 0 và không quá 1000.");
        // mô tả quá 4000 ký tự thì báo lỗi
        if (request.Description?.Trim().Length > 4000) return CourseworkResult.Invalid("Mô tả tối đa 4000 ký tự.");
        // bài tự luận hoặc không cần kiểm câu hỏi thì hợp lệ
        if (type != AssignmentTypes.Quiz || !requireQuestions) return null;

        // bỏ các câu hỏi để trống
        var inputs = request.Questions.Where(q => !IsBlank(q)).ToList();
        // không có câu hỏi nào thì báo lỗi
        if (inputs.Count == 0) return CourseworkResult.Invalid("Bài trắc nghiệm cần ít nhất 1 câu hỏi.");
        // quá 200 câu hỏi thì báo lỗi
        if (inputs.Count > 200) return CourseworkResult.Invalid("Bài trắc nghiệm tối đa 200 câu hỏi.");

        // duyệt từng câu hỏi
        for (var i = 0; i < inputs.Count; i++)
        {
            // kiểm tra và chuyển câu hỏi
            var error = ToQuestion(inputs[i], i + 1, out var question);
            // câu hỏi sai thì báo lỗi
            if (error != null) return CourseworkResult.Invalid(error);
            // thêm câu hỏi vào danh sách lưu
            questions.Add(question!);
        }
        // dữ liệu hợp lệ
        return null;
    }

    // kiểm tra và chuyển một câu hỏi trắc nghiệm để lưu
    private static string? ToQuestion(QuestionInput input, int number, out Question? question)
    {
        // mặc định chưa có câu hỏi
        question = null;
        // lấy loại câu hỏi, sai thì mặc định là trắc nghiệm
        var questionType = QuestionTypes.All.FirstOrDefault(t => t == input.QuestionType?.Trim()) ?? QuestionTypes.MultipleChoice;
        // lấy nội dung câu hỏi
        var content = input.Content?.Trim();
        // chưa nhập nội dung thì báo lỗi
        if (string.IsNullOrEmpty(content)) return $"Câu {number}: nhập nội dung câu hỏi.";
        // nội dung quá 4000 ký tự thì báo lỗi
        if (content.Length > 4000) return $"Câu {number}: nội dung tối đa 4000 ký tự.";

        // lấy giải thích đáp án
        var explanation = Clean(input.Explanation);
        // giải thích quá 2000 ký tự thì báo lỗi
        if (explanation?.Length > 2000) return $"Câu {number}: giải thích tối đa 2000 ký tự.";

        // câu hỏi điền khuyết
        if (QuestionTypes.IsFillBlank(questionType))
        {
            // tách các đáp án đúng theo dấu |
            var answers = (input.CorrectText ?? "").Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            // chưa nhập đáp án thì báo lỗi
            if (answers.Length == 0) return $"Câu {number}: nhập đáp án cho câu điền khuyết.";
            // ghép lại các đáp án theo dạng "a | b"
            var correctText = string.Join(" | ", answers);
            // đáp án quá 500 ký tự thì báo lỗi
            if (correctText.Length > 500) return $"Câu {number}: đáp án điền khuyết tối đa 500 ký tự.";
            // tạo câu hỏi điền khuyết
            question = new Question { Content = content, QuestionType = questionType, CorrectText = correctText, Explanation = explanation };
            // câu hỏi hợp lệ
            return null;
        }

        // lấy 4 phương án A, B, C, D
        var options = new[] { Clean(input.OptionA), Clean(input.OptionB), Clean(input.OptionC), Clean(input.OptionD) };
        // phương án quá 191 ký tự thì báo lỗi
        if (options.Any(o => o?.Length > 191)) return $"Câu {number}: mỗi phương án tối đa 191 ký tự.";
        // ít hơn 2 phương án thì báo lỗi
        if (options.Count(o => o != null) < 2) return $"Câu {number}: cần ít nhất 2 phương án.";

        // lấy đáp án đúng, đổi sang chữ hoa
        var correct = input.CorrectAnswer?.Trim().ToUpperInvariant();
        // tìm vị trí đáp án đúng trong A, B, C, D
        var index = correct is { Length: 1 } ? Array.IndexOf(QuestionTypes.OptionKeys, correct) : -1;
        // đáp án đúng không hợp lệ hoặc phương án đó trống thì báo lỗi
        if (index < 0 || options[index] == null) return $"Câu {number}: chọn đáp án đúng trong các phương án đã nhập.";

        // tạo câu hỏi trắc nghiệm
        question = new Question
        {
            // nội dung câu hỏi
            Content = content,
            // loại câu hỏi
            QuestionType = questionType,
            // phương án A
            OptionA = options[0],
            // phương án B
            OptionB = options[1],
            // phương án C
            OptionC = options[2],
            // phương án D
            OptionD = options[3],
            // đáp án đúng
            CorrectAnswer = correct,
            // giải thích
            Explanation = explanation
        };
        // câu hỏi hợp lệ
        return null;
    }

    // kiểm tra câu hỏi có để trống hoàn toàn không
    private static bool IsBlank(QuestionInput q) =>
        // nội dung và phương án A, B đều trống
        string.IsNullOrWhiteSpace(q.Content) && string.IsNullOrWhiteSpace(q.OptionA) && string.IsNullOrWhiteSpace(q.OptionB)
        // phương án C, D và đáp án điền khuyết đều trống
        && string.IsNullOrWhiteSpace(q.OptionC) && string.IsNullOrWhiteSpace(q.OptionD) && string.IsNullOrWhiteSpace(q.CorrectText);

    // bỏ khoảng trắng thừa, chuỗi trống thì trả về null
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // bỏ phần giây của thời gian
    private static DateTime TrimSeconds(DateTime value) =>
        // tạo lại thời gian với giây bằng 0
        new(value.Year, value.Month, value.Day, value.Hour, value.Minute, 0, DateTimeKind.Unspecified);
}
