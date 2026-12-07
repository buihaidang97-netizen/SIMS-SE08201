using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

public class AssignmentService : IAssignmentService
{
    private const string AttachmentFolder = "assignments";

    private readonly IAssignmentRepository _assignments;
    private readonly IFileStorage _files;
    private readonly IAssignmentNotificationService _notifications;
    private readonly AssignmentClock _clock;
    private readonly ILogger<AssignmentService> _logger;

    public AssignmentService(IAssignmentRepository assignments, IFileStorage files,
        IAssignmentNotificationService notifications, AssignmentClock clock, ILogger<AssignmentService> logger)
    {
        _assignments = assignments;
        _files = files;
        _notifications = notifications;
        _clock = clock;
        _logger = logger;
    }

    /// <summary>Danh sách bài tập: giảng viên thấy bài của lớp mình phụ trách, Admin thấy toàn bộ (chỉ xem).</summary>
    public async Task<AssignmentIndexViewModel> GetIndexAsync(int actorId, bool isAdmin, AssignmentFilter filter)
    {
        int? scope = isAdmin ? null : actorId;
        var now = _clock.Now;
        var items = await _assignments.ListAsync(scope, filter);
        return new AssignmentIndexViewModel
        {
            Filter = filter,
            Items = items.Select(i => i with { IsOpen = i.Deadline > now }).ToList(),
            Classes = await _assignments.GetClassOptionsAsync(scope),
            CanManage = !isAdmin
        };
    }

    public async Task<IReadOnlyList<CourseClassOptionDto>> GetTeacherClassesAsync(int teacherId) =>
        await _assignments.GetClassOptionsAsync(teacherId);

    /// <summary>Form sửa bài tập của giảng viên phụ trách; null nếu không tìm thấy hoặc không phải lớp của mình.</summary>
    public async Task<AssignmentFormViewModel?> GetEditFormAsync(int teacherId, int assignmentId)
    {
        var detail = await _assignments.GetDetailAsync(assignmentId);
        if (detail == null || detail.TeacherId != teacherId) return null;

        var questions = await _assignments.GetQuestionsAsync(assignmentId);
        return new AssignmentFormViewModel
        {
            AssignmentId = detail.AssignmentId,
            ClassId = detail.ClassId,
            Title = detail.Title,
            Type = detail.Type,
            Deadline = detail.Deadline,
            MaxScore = detail.MaxScore,
            Description = detail.Description,
            ShowAnswers = detail.ShowAnswers,
            Questions = questions.Select(q => new QuestionFormViewModel
            {
                Content = q.Content,
                QuestionType = q.QuestionType,
                OptionA = q.OptionA,
                OptionB = q.OptionB,
                OptionC = q.OptionC,
                OptionD = q.OptionD,
                CorrectAnswer = q.CorrectAnswer,
                CorrectText = q.CorrectText,
                Explanation = q.Explanation
            }).ToList(),
            Classes = await _assignments.GetClassOptionsAsync(teacherId),
            HasSubmissions = await _assignments.HasSubmissionsAsync(assignmentId),
            CurrentAttachmentName = detail.AttachmentName
        };
    }

    /// <summary>Chi tiết bài tập kèm sĩ số/đã nộp/đã chấm và đáp án quiz (chỉ người quản lý/Admin xem).</summary>
    public async Task<AssignmentDetailsViewModel?> GetDetailsAsync(int actorId, bool isAdmin, int assignmentId)
    {
        var detail = await _assignments.GetDetailAsync(assignmentId);
        if (detail == null || (!isAdmin && detail.TeacherId != actorId)) return null;

        var questions = detail.IsQuiz ? await _assignments.GetQuestionsAsync(assignmentId) : [];
        return new AssignmentDetailsViewModel
        {
            Assignment = detail with { IsOpen = detail.Deadline > _clock.Now },
            Counts = await _assignments.GetCountsAsync(assignmentId, detail.ClassId),
            Questions = QuizMapper.ToViewModels(questions, reveal: true),
            CanManage = !isAdmin
        };
    }

    /// <summary>
    /// Tạo bài tập cho lớp giảng viên phụ trách. Sau khi bài tập đã commit mới gọi thông báo của Ngọc;
    /// thông báo lỗi không làm mất bài tập, chỉ trả về cảnh báo trong Message.
    /// </summary>
    public async Task<CourseworkResult> CreateAsync(int teacherId, AssignmentSaveRequest request, UploadedFile? attachment,
        CancellationToken cancellationToken = default)
    {
        var owner = await CheckClassAsync(teacherId, request.ClassId);
        if (owner != null) return owner;

        var deadline = request.Deadline;
        if (deadline == null) return CourseworkResult.Invalid("Chọn hạn nộp.");
        if (deadline.Value <= _clock.Now) return CourseworkResult.Invalid("Hạn nộp phải ở tương lai.");

        var validation = ValidateFields(request, out var type, out var questions);
        if (validation != null) return validation;

        string? attachmentPath = null;
        if (attachment != null && type == AssignmentTypes.Essay)
        {
            var fileError = CourseworkFileRules.Validate(attachment, CourseworkFileRules.AttachmentExtensions, CourseworkFileRules.AttachmentMaxBytes);
            if (fileError != null) return CourseworkResult.Invalid(fileError);
            attachmentPath = await _files.SaveAsync(AttachmentFolder, attachment, cancellationToken);
        }

        var assignment = new Assignment
        {
            ClassId = request.ClassId,
            Title = request.Title!.Trim(),
            Type = type,
            Description = Clean(request.Description),
            Deadline = TrimSeconds(deadline.Value),
            MaxScore = request.MaxScore,
            ShowAnswers = type == AssignmentTypes.Quiz && request.ShowAnswers,
            AttachmentPath = attachmentPath,
            CreatedAt = _clock.Now
        };

        try
        {
            await _assignments.AddAsync(assignment, questions);
        }
        catch
        {
            _files.Delete(attachmentPath);
            throw;
        }

        var notice = await _notifications.PublishCreatedAsync(teacherId, assignment.AssignmentId, cancellationToken);
        if (!notice.Succeeded)
        {
            _logger.LogWarning("Thông báo bài tập {AssignmentId} không gửi được: {Code}", assignment.AssignmentId, notice.Code);
            return CourseworkResult.Warn(assignment.AssignmentId,
                $"Đã tạo bài tập nhưng chưa gửi được thông báo cho sinh viên ({notice.Code}).");
        }

        return CourseworkResult.Ok(assignment.AssignmentId,
            $"Đã tạo bài tập và thông báo cho {notice.RecipientCount} sinh viên.");
    }

    /// <summary>
    /// Sửa bài tập. Khi đã có bài nộp thì giữ nguyên loại bài và câu hỏi để điểm đã chấm không bị lệch.
    /// Lớp chuyển sang phải vẫn do giảng viên phụ trách.
    /// </summary>
    public async Task<CourseworkResult> UpdateAsync(int teacherId, AssignmentSaveRequest request, UploadedFile? attachment)
    {
        if (request.AssignmentId is not { } id) return CourseworkResult.NotFound("Không tìm thấy bài tập.");
        var assignment = await _assignments.FindAsync(id);
        if (assignment == null) return CourseworkResult.NotFound("Không tìm thấy bài tập.");

        var current = await CheckClassAsync(teacherId, assignment.ClassId);
        if (current != null) return current;

        var hasSubmissions = await _assignments.HasSubmissionsAsync(id);
        if (hasSubmissions && request.ClassId != assignment.ClassId)
            return CourseworkResult.Invalid("Bài tập đã có bài nộp nên không đổi được lớp.");
        var target = await CheckClassAsync(teacherId, request.ClassId);
        if (target != null) return target;

        if (request.Deadline == null) return CourseworkResult.Invalid("Chọn hạn nộp.");

        var effective = hasSubmissions ? request with { Type = assignment.Type } : request;
        var validation = ValidateFields(effective, out var type, out var questions, requireQuestions: !hasSubmissions);
        if (validation != null) return validation;

        string? newPath = null;
        if (attachment != null && type == AssignmentTypes.Essay)
        {
            var fileError = CourseworkFileRules.Validate(attachment, CourseworkFileRules.AttachmentExtensions, CourseworkFileRules.AttachmentMaxBytes);
            if (fileError != null) return CourseworkResult.Invalid(fileError);
            newPath = await _files.SaveAsync(AttachmentFolder, attachment);
        }

        var oldPath = assignment.AttachmentPath;
        assignment.ClassId = request.ClassId;
        assignment.Title = request.Title!.Trim();
        assignment.Type = type;
        assignment.Description = Clean(request.Description);
        assignment.Deadline = TrimSeconds(request.Deadline.Value);
        assignment.MaxScore = request.MaxScore;
        assignment.ShowAnswers = type == AssignmentTypes.Quiz && request.ShowAnswers;
        if (newPath != null) assignment.AttachmentPath = newPath;
        else if (request.RemoveAttachment || type == AssignmentTypes.Quiz) assignment.AttachmentPath = null;

        try
        {
            await _assignments.UpdateAsync(assignment, hasSubmissions ? null : (type == AssignmentTypes.Quiz ? questions : []));
        }
        catch
        {
            _files.Delete(newPath);
            throw;
        }

        if (oldPath != null && oldPath != assignment.AttachmentPath) _files.Delete(oldPath);
        return CourseworkResult.Ok(id, hasSubmissions && AssignmentTypes.IsQuiz(type)
            ? "Đã lưu bài tập. Câu hỏi được giữ nguyên vì đã có sinh viên nộp bài."
            : "Đã lưu bài tập.");
    }

    /// <summary>
    /// Xóa bài tập của lớp giảng viên phụ trách. Đã có bài nộp thì không cho xóa để giữ điểm của sinh viên.
    /// Xóa xong mới xóa file đề trên máy chủ.
    /// </summary>
    public async Task<CourseworkResult> DeleteAsync(int teacherId, int assignmentId)
    {
        var assignment = await _assignments.FindAsync(assignmentId);
        if (assignment == null) return CourseworkResult.NotFound("Không tìm thấy bài tập.");

        var owner = await CheckClassAsync(teacherId, assignment.ClassId);
        if (owner != null) return owner;
        if (await _assignments.HasSubmissionsAsync(assignmentId))
            return CourseworkResult.Invalid("Bài tập đã có sinh viên nộp nên không xóa được. Bạn có thể sửa hạn nộp hoặc nội dung.");

        var attachment = assignment.AttachmentPath;
        var title = assignment.Title;
        await _assignments.DeleteAsync(assignment);
        _files.Delete(attachment);
        return CourseworkResult.Ok(assignmentId, $"Đã xóa bài tập \"{title}\".");
    }

    public async Task<StoredFile?> OpenAttachmentAsync(int actorId, string role, int assignmentId)
    {
        var detail = await _assignments.GetDetailAsync(assignmentId);
        if (detail?.AttachmentPath == null) return null;

        var allowed = role switch
        {
            Roles.Admin => true,
            Roles.Teacher => detail.TeacherId == actorId,
            Roles.Student => await _assignments.IsActiveStudentAsync(actorId, detail.ClassId),
            _ => false
        };
        if (!allowed) return null;

        var stream = _files.OpenRead(detail.AttachmentPath);
        return stream == null ? null : new StoredFile(stream, detail.AttachmentName!, StoredFileName.ContentType(detail.AttachmentName));
    }

    private async Task<CourseworkResult?> CheckClassAsync(int teacherId, int classId)
    {
        var (exists, owner) = await _assignments.GetClassOwnerAsync(classId);
        if (!exists) return CourseworkResult.Invalid("Lớp học không tồn tại.");
        return owner == teacherId ? null : CourseworkResult.Forbidden("Bạn chỉ được giao bài cho lớp mình phụ trách.");
    }

    /// <summary>Kiểm tra tiêu đề, loại bài, thang điểm và ngân hàng câu hỏi; trả về câu hỏi đã chuẩn hóa để lưu.</summary>
    internal static CourseworkResult? ValidateFields(AssignmentSaveRequest request, out string type, out List<Question> questions,
        bool requireQuestions = true)
    {
        questions = [];
        type = AssignmentTypes.All.FirstOrDefault(t => string.Equals(t, request.Type?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "";

        var title = request.Title?.Trim();
        if (string.IsNullOrEmpty(title)) return CourseworkResult.Invalid("Nhập tiêu đề bài tập.");
        if (title.Length > 200) return CourseworkResult.Invalid("Tiêu đề tối đa 200 ký tự.");
        if (type.Length == 0) return CourseworkResult.Invalid("Loại bài phải là Tự luận hoặc Trắc nghiệm.");
        if (double.IsNaN(request.MaxScore) || request.MaxScore <= 0 || request.MaxScore > 1000)
            return CourseworkResult.Invalid("Thang điểm phải lớn hơn 0 và không quá 1000.");
        if (request.Description?.Trim().Length > 4000) return CourseworkResult.Invalid("Mô tả tối đa 4000 ký tự.");
        if (type != AssignmentTypes.Quiz || !requireQuestions) return null;

        var inputs = request.Questions.Where(q => !IsBlank(q)).ToList();
        if (inputs.Count == 0) return CourseworkResult.Invalid("Bài trắc nghiệm cần ít nhất 1 câu hỏi.");
        if (inputs.Count > 200) return CourseworkResult.Invalid("Bài trắc nghiệm tối đa 200 câu hỏi.");

        for (var i = 0; i < inputs.Count; i++)
        {
            var error = ToQuestion(inputs[i], i + 1, out var question);
            if (error != null) return CourseworkResult.Invalid(error);
            questions.Add(question!);
        }
        return null;
    }

    private static string? ToQuestion(QuestionInput input, int number, out Question? question)
    {
        question = null;
        var questionType = QuestionTypes.All.FirstOrDefault(t => t == input.QuestionType?.Trim()) ?? QuestionTypes.MultipleChoice;
        var content = input.Content?.Trim();
        if (string.IsNullOrEmpty(content)) return $"Câu {number}: nhập nội dung câu hỏi.";
        if (content.Length > 4000) return $"Câu {number}: nội dung tối đa 4000 ký tự.";

        var explanation = Clean(input.Explanation);
        if (explanation?.Length > 2000) return $"Câu {number}: giải thích tối đa 2000 ký tự.";

        if (QuestionTypes.IsFillBlank(questionType))
        {
            var answers = (input.CorrectText ?? "").Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (answers.Length == 0) return $"Câu {number}: nhập đáp án cho câu điền khuyết.";
            var correctText = string.Join(" | ", answers);
            if (correctText.Length > 500) return $"Câu {number}: đáp án điền khuyết tối đa 500 ký tự.";
            question = new Question { Content = content, QuestionType = questionType, CorrectText = correctText, Explanation = explanation };
            return null;
        }

        var options = new[] { Clean(input.OptionA), Clean(input.OptionB), Clean(input.OptionC), Clean(input.OptionD) };
        if (options.Any(o => o?.Length > 191)) return $"Câu {number}: mỗi phương án tối đa 191 ký tự.";
        if (options.Count(o => o != null) < 2) return $"Câu {number}: cần ít nhất 2 phương án.";

        var correct = input.CorrectAnswer?.Trim().ToUpperInvariant();
        var index = correct is { Length: 1 } ? Array.IndexOf(QuestionTypes.OptionKeys, correct) : -1;
        if (index < 0 || options[index] == null) return $"Câu {number}: chọn đáp án đúng trong các phương án đã nhập.";

        question = new Question
        {
            Content = content,
            QuestionType = questionType,
            OptionA = options[0],
            OptionB = options[1],
            OptionC = options[2],
            OptionD = options[3],
            CorrectAnswer = correct,
            Explanation = explanation
        };
        return null;
    }

    private static bool IsBlank(QuestionInput q) =>
        string.IsNullOrWhiteSpace(q.Content) && string.IsNullOrWhiteSpace(q.OptionA) && string.IsNullOrWhiteSpace(q.OptionB)
        && string.IsNullOrWhiteSpace(q.OptionC) && string.IsNullOrWhiteSpace(q.OptionD) && string.IsNullOrWhiteSpace(q.CorrectText);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static DateTime TrimSeconds(DateTime value) =>
        new(value.Year, value.Month, value.Day, value.Hour, value.Minute, 0, DateTimeKind.Unspecified);
}
