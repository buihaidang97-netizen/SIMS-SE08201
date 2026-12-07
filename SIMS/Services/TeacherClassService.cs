using SIMS.Interfaces;
using SIMS.Models;

namespace SIMS.Services;

/// <summary>
/// Lớp phụ trách của giảng viên: chỉ đọc + tính toán. Điểm danh từng buổi làm ở trang Điểm danh của Ngọc
/// (/Attendance), nên service này không ghi gì vào bảng attendances.
/// </summary>
public class TeacherClassService : ITeacherClassService
{
    private readonly ITeacherClassRepository _repo;
    private readonly TimeProvider _clock;

    public TeacherClassService(ITeacherClassRepository repo, TimeProvider clock)
    {
        _repo = repo;
        _clock = clock;
    }

    private DateTime Today => _clock.GetLocalNow().Date;

    public async Task<TeacherClassListViewModel> GetListAsync(int teacherId, string? search, int? majorFilter,
        TeacherClassQuickFilter quickFilter = TeacherClassQuickFilter.All)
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
            r.Sessions.Count(s => s.Date.Date < today), r.Sessions.Count,
            r.Sessions.Any(s => s.Date.Date == today))).ToList();

        var counts = new TeacherClassFilterCounts(cards.Count,
            cards.Count(c => Matches(c, TeacherClassQuickFilter.Teaching)),
            cards.Count(c => Matches(c, TeacherClassQuickFilter.NotStarted)),
            cards.Count(c => Matches(c, TeacherClassQuickFilter.Today)));
        if (!Enum.IsDefined(quickFilter)) quickFilter = TeacherClassQuickFilter.All;

        return new TeacherClassListViewModel(cards.Where(c => Matches(c, quickFilter)).ToList(), search,
            majorFilter is 0 ? null : majorFilter, majors, rows.Count, quickFilter, counts);
    }

    public async Task<TeacherClassOutcome<TeacherClassDetailViewModel>> GetDetailAsync(int teacherId, int classId)
    {
        var head = await _repo.GetHeadAsync(classId);
        if (head == null)
            return TeacherClassOutcome<TeacherClassDetailViewModel>.Fail(TeacherClassResult.NotFound);
        if (head.TeacherId != teacherId)
            return TeacherClassOutcome<TeacherClassDetailViewModel>.Fail(TeacherClassResult.Forbidden);

        var today = Today;
        var sessions = (await _repo.GetSessionsAsync(classId))
            .Select(s => s with
            {
                State = s.Date.Date == today ? TeacherSessionState.Today
                    : s.Date.Date < today ? TeacherSessionState.Past : TeacherSessionState.Upcoming
            })
            .ToList();
        var students = await _repo.GetStudentsAsync(classId);
        var marked = students.Sum(s => s.Present + s.Late + s.Absent);

        var model = new TeacherClassDetailViewModel(head.ClassId, head.Code, head.SubjectCode, head.SubjectName, head.MajorCode, head.MajorName,
            ClassStatusRules.Compute(head.StartDate, head.EndDate, today, head.StoredStatus),
            ScheduleSummary.Describe(sessions.Select(s => (s.Date, s.SlotNumber))),
            sessions.Count(s => s.State == TeacherSessionState.Past),
            marked == 0 ? null : (double)students.Sum(s => s.Present + s.Late) / marked,
            students, sessions);
        return new TeacherClassOutcome<TeacherClassDetailViewModel>(TeacherClassResult.Success, model);
    }

    private static bool Matches(TeacherClassCardDto card, TeacherClassQuickFilter filter) => filter switch
    {
        TeacherClassQuickFilter.Teaching => card.Status == ClassStatusRules.Ongoing,
        TeacherClassQuickFilter.NotStarted => card.Status == ClassStatusRules.NotStarted,
        TeacherClassQuickFilter.Today => card.HasSessionToday,
        _ => true
    };

    private static bool Contains(string value, string term) => value.Contains(term, StringComparison.OrdinalIgnoreCase);
}
