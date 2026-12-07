using SIMS.Interfaces;
using SIMS.Models;

namespace SIMS.Services;

/// <summary>
/// Lớp phụ trách của giảng viên. Chỉ đọc + tính toán; phiếu điểm danh đọc/ghi hoàn toàn qua
/// <see cref="IAttendanceService"/> của Ngọc (quyền, danh sách SV hợp lệ, định dạng P/L/A, ghi chú,
/// giao dịch đều do service đó xử lý) để dữ liệu trong bảng attendances luôn cùng một dạng.
/// </summary>
public class TeacherClassService : ITeacherClassService
{
    private readonly ITeacherClassRepository _repo;
    private readonly IAttendanceService _attendance;
    private readonly TimeProvider _clock;
    private readonly ILogger<TeacherClassService> _logger;

    public TeacherClassService(ITeacherClassRepository repo, IAttendanceService attendance, TimeProvider clock, ILogger<TeacherClassService> logger)
    {
        _repo = repo;
        _attendance = attendance;
        _clock = clock;
        _logger = logger;
    }

    private DateTime Today => _clock.GetLocalNow().Date;

    public async Task<TeacherClassListViewModel> GetListAsync(int teacherId, string? search, int? majorFilter)
    {
        var today = Today;
        var rows = await _repo.GetClassesAsync(teacherId);
        var majors = rows.Where(r => r.MajorCode != null)
            .DistinctBy(r => r.MajorId).OrderBy(r => r.MajorCode)
            .Select(r => new ClassOptionDto(r.MajorId, r.MajorCode!)).ToList();

        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var filtered = rows.Where(r =>
            (majorFilter is null or 0 || r.MajorId == majorFilter)
            && (search == null || Contains(r.Code, search) || Contains(r.SubjectCode, search) || Contains(r.SubjectName, search)));

        var cards = filtered.Select(r => new TeacherClassCardDto(r.ClassId, r.Code, r.SubjectCode, r.SubjectName, r.MajorCode,
            ClassStatusRules.Compute(r.StartDate, r.EndDate, today, r.StoredStatus),
            ScheduleSummary.Describe(r.Sessions), r.ActiveStudents,
            r.Sessions.Count(s => s.Date.Date < today), r.Sessions.Count)).ToList();

        return new TeacherClassListViewModel(cards, search, majorFilter is 0 ? null : majorFilter, majors, rows.Count);
    }

    public async Task<TeacherClassOutcome<TeacherClassDetailViewModel>> GetDetailAsync(int teacherId, int classId, int? sessionId)
    {
        var head = await _repo.GetHeadAsync(classId);
        if (head == null)
            return TeacherClassOutcome<TeacherClassDetailViewModel>.Fail(TeacherClassResult.NotFound);
        if (head.TeacherId != teacherId)
            return TeacherClassOutcome<TeacherClassDetailViewModel>.Fail(TeacherClassResult.Forbidden);

        var sessions = await LoadSessionsAsync(classId);
        var selected = sessionId == null ? DefaultSession(sessions) : sessions.FirstOrDefault(s => s.SessionId == sessionId);
        if (sessionId != null && selected == null)
            return TeacherClassOutcome<TeacherClassDetailViewModel>.Fail(TeacherClassResult.NotFound);

        TeacherAttendanceSheetDto? sheet = null;
        string? message = null;
        if (selected != null)
        {
            var result = await _attendance.GetSheetAsync(teacherId, classId, selected.SessionId);
            if (result.Succeeded)
                sheet = new TeacherAttendanceSheetDto(selected, selected.State != TeacherSessionState.Upcoming, result.Data!.Students);
            else if (MapFailure(result.Code) is { } blocked)
                return TeacherClassOutcome<TeacherClassDetailViewModel>.Fail(blocked);
            else
                message = FirstMessage(result.Errors);
        }

        var students = await _repo.GetStudentsAsync(classId);
        var marked = students.Sum(s => s.Present + s.Late + s.Absent);
        var model = new TeacherClassDetailViewModel(head.ClassId, head.Code, head.SubjectCode, head.SubjectName, head.MajorCode, head.MajorName,
            ClassStatusRules.Compute(head.StartDate, head.EndDate, Today, head.StoredStatus),
            ScheduleSummary.Describe(sessions.Select(s => (s.Date, s.SlotNumber))),
            sessions.Count(s => s.State == TeacherSessionState.Past),
            marked == 0 ? null : (double)students.Sum(s => s.Present + s.Late) / marked,
            students, sessions, sheet);
        return new TeacherClassOutcome<TeacherClassDetailViewModel>(TeacherClassResult.Success, model, message);
    }

    public async Task<TeacherClassOutcome<TeacherClassDetailViewModel>> SaveAttendanceAsync(int teacherId, TeacherAttendanceForm form)
    {
        var head = await _repo.GetHeadAsync(form.ClassId);
        if (head == null)
            return TeacherClassOutcome<TeacherClassDetailViewModel>.Fail(TeacherClassResult.NotFound);
        if (head.TeacherId != teacherId)
            return TeacherClassOutcome<TeacherClassDetailViewModel>.Fail(TeacherClassResult.Forbidden);

        var session = (await LoadSessionsAsync(form.ClassId)).FirstOrDefault(s => s.SessionId == form.SessionId);
        if (session == null)
            return TeacherClassOutcome<TeacherClassDetailViewModel>.Fail(TeacherClassResult.NotFound);
        if (session.State == TeacherSessionState.Upcoming)
            return TeacherClassOutcome<TeacherClassDetailViewModel>.Fail(TeacherClassResult.SessionLocked, "Chưa tới ngày học, chưa thể điểm danh buổi này.");

        // Gửi nguyên trạng thái (P/L/A) và ghi chú; chuẩn hóa + kiểm tra do AttendanceService của Ngọc đảm nhận.
        var request = new SaveAttendanceRequest(form.ClassId, form.SessionId,
            form.Students.Select(r => new SaveAttendanceStudentRequest(r.StudentId, r.Status, r.Note)).ToList());
        var saved = await _attendance.SaveAsync(teacherId, request);
        if (!saved.Succeeded)
        {
            _logger.LogWarning("Lưu điểm danh buổi {SessionId} lớp {ClassCode} thất bại: {Code}", form.SessionId, head.Code, saved.Code);
            return TeacherClassOutcome<TeacherClassDetailViewModel>.Fail(
                MapFailure(saved.Code) ?? TeacherClassResult.AttendanceFailed, FirstMessage(saved.Errors));
        }

        var refreshed = await GetDetailAsync(teacherId, form.ClassId, form.SessionId);
        return refreshed with { Message = $"Đã lưu điểm danh {saved.Data} sinh viên." };
    }

    private async Task<List<TeacherClassSessionDto>> LoadSessionsAsync(int classId)
    {
        var today = Today;
        return (await _repo.GetSessionsAsync(classId))
            .Select(s => s with
            {
                State = s.Date.Date == today ? TeacherSessionState.Today
                    : s.Date.Date < today ? TeacherSessionState.Past : TeacherSessionState.Upcoming
            })
            .ToList();
    }

    // Mở trang: buổi hôm nay; không có thì buổi gần nhất đã qua; chưa có buổi nào qua thì buổi đầu tiên.
    private static TeacherClassSessionDto? DefaultSession(List<TeacherClassSessionDto> sessions) =>
        sessions.FirstOrDefault(s => s.State == TeacherSessionState.Today)
        ?? sessions.LastOrDefault(s => s.State == TeacherSessionState.Past)
        ?? sessions.FirstOrDefault();

    private static TeacherClassResult? MapFailure(AttendanceResultCode code) => code switch
    {
        AttendanceResultCode.Forbidden => TeacherClassResult.Forbidden,
        AttendanceResultCode.NotFound => TeacherClassResult.NotFound,
        _ => null
    };

    private static string FirstMessage(IEnumerable<AttendanceError> errors) =>
        string.Join(" ", errors.Select(e => e.Message).Distinct().Take(3)) is { Length: > 0 } text ? text : "Không thể xử lý điểm danh. Hãy tải lại và thử lại.";

    private static bool Contains(string value, string term) => value.Contains(term, StringComparison.OrdinalIgnoreCase);
}
