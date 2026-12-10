using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

public class ClassService : IClassService
{
    // Thời khóa biểu chỉ hỏi ô bận trong khoảng hợp lý để tránh truy vấn quá rộng.
    private const int MaxBusyRangeDays = 400;

    private readonly IClassRepository _repo;
    private readonly IAnnouncementService _announcements;
    private readonly TimeProvider _clock;
    private readonly ILogger<ClassService> _logger;

    public ClassService(IClassRepository repo, IAnnouncementService announcements, TimeProvider clock, ILogger<ClassService> logger)
    {
        _repo = repo;
        _announcements = announcements;
        _clock = clock;
        _logger = logger;
    }

    private DateTime Today => _clock.GetLocalNow().Date;

    /// <summary>Danh sách lớp kèm sĩ số, tiến độ và trạng thái tự tính theo ngày hôm nay.</summary>
    public async Task<List<ClassListItemDto>> GetAllAsync()
    {
        var today = Today;
        var list = await _repo.GetListAsync(today);
        return list.Select(c => c with { Status = ClassStatusRules.Compute(c.StartDate, c.EndDate, today, c.Status) }).ToList();
    }

    /// <summary>
    /// Lọc theo từ khóa + ngành + môn + học kỳ, đếm số lớp của từng chip trên tập đó, rồi mới áp chip.
    /// Lựa chọn của các select lấy từ chính danh sách lớp; giá trị không có trong lựa chọn thì bỏ qua.
    /// </summary>
    public async Task<ClassListViewModel> GetListAsync(string? search, int? major = null, int? subject = null, string? semester = null,
        ClassQuickFilter filter = ClassQuickFilter.All)
    {
        if (!Enum.IsDefined(filter)) filter = ClassQuickFilter.All;
        search = ListSearch.Normalize(search);
        semester = string.IsNullOrWhiteSpace(semester) ? null : semester.Trim();
        var all = await GetAllAsync();
        var majors = all.Where(c => c.MajorId > 0).GroupBy(c => c.MajorId)
            .Select(g => new SubjectOptionDto(g.Key, g.First().MajorName)).OrderBy(o => o.Label).ToList();
        var subjects = all.Where(c => c.SubjectId > 0).GroupBy(c => c.SubjectId)
            .Select(g => new SubjectOptionDto(g.Key, $"{g.First().SubjectCode} — {g.First().SubjectName}")).OrderBy(o => o.Label).ToList();
        var semesters = all.Select(c => c.Semester).OfType<string>().Distinct().OrderDescending().ToList();
        if (major != null && majors.All(o => o.Id != major)) major = null;
        if (subject != null && subjects.All(o => o.Id != subject)) subject = null;
        if (semester != null && !semesters.Contains(semester)) semester = null;

        var matched = all.Where(c => ListSearch.Matches(search, c.Code, c.Name, c.SubjectCode, c.SubjectName, c.TeacherName)
                                     && (major == null || c.MajorId == major)
                                     && (subject == null || c.SubjectId == subject)
                                     && (semester == null || c.Semester == semester)).ToList();
        var counts = Enum.GetValues<ClassQuickFilter>().ToDictionary(f => f, f => matched.Count(c => Is(c, f)));
        var rows = matched.Where(c => Is(c, filter)).ToList();
        return new ClassListViewModel(rows, search, major, subject, semester, filter, counts, majors, subjects, semesters, all.Count);
    }

    private static bool Is(ClassListItemDto c, ClassQuickFilter filter) => filter switch
    {
        ClassQuickFilter.Ongoing => c.Status == ClassStatusRules.Ongoing,
        ClassQuickFilter.NotStarted => c.Status == ClassStatusRules.NotStarted,
        ClassQuickFilter.Closed => c.Status == ClassStatusRules.Closed,
        ClassQuickFilter.Full => c.ActiveStudents >= c.Capacity,
        ClassQuickFilter.NoTeacher => c.TeacherName == null,
        _ => true
    };

    /// <summary>Chi tiết lớp; trạng thái tự tính từ ngày bắt đầu / kết thúc.</summary>
    public async Task<ClassDetailDto?> GetDetailAsync(int classId)
    {
        var detail = await _repo.GetDetailAsync(classId);
        return detail == null ? null
            : detail with { Status = ClassStatusRules.Compute(detail.StartDate, detail.EndDate, Today, detail.Status) };
    }

    public Task<ClassRoom?> GetByIdAsync(int classId) => _repo.GetByIdAsync(classId);

    public Task<ClassFormOptions> GetFormOptionsAsync() => _repo.GetFormOptionsAsync();

    /// <summary>Ô đã bận (trùng phòng/GV) để tô trên thời khóa biểu; khoảng ngày bị giới hạn.</summary>
    public async Task<List<ScheduleConflictDto>> GetBusyAsync(int? roomId, int? teacherId, DateTime from, DateTime to, int? excludeClassId = null)
    {
        if (to < from || (to - from).TotalDays > MaxBusyRangeDays)
            return [];
        return await _repo.GetBusyAsync(roomId, teacherId, from, to, excludeClassId);
    }

    /// <summary>
    /// Mở lớp: kiểm tra thông tin (mã, ngành → môn, GV), sinh buổi từ các ô Thứ+Ca và chặn nếu có buổi
    /// trùng phòng hoặc trùng GV: chưa xác nhận thì không lưu gì và trả danh sách trùng; người dùng xác nhận
    /// (AllowConflicts) thì vẫn tạo. Sức chứa lấy theo phòng, học kỳ để trống, trạng thái tự tính theo ngày.
    /// </summary>
    public async Task<ClassOperationResult> CreateAsync(ClassRoom info, ClassScheduleRequest schedule)
    {
        Normalize(info);
        var invalid = await ValidateInfoAsync(info, excludeClassId: 0);
        if (invalid != null)
            return ClassOperationResult.Fail(invalid.Value);

        var room = await _repo.GetRoomAsync(schedule.RoomId);
        if (room == null || !ClassScheduleGenerator.IsValid(schedule.Picks, schedule.TotalSessions))
            return ClassOperationResult.Fail(ClassResult.InvalidSchedule);

        var slots = (await _repo.GetSlotsAsync()).ToDictionary(s => s.SlotNumber);
        if (schedule.Picks.Any(p => !slots.ContainsKey(p.SlotNumber)))
            return ClassOperationResult.Fail(ClassResult.InvalidSchedule);

        var planned = ClassScheduleGenerator.Generate(schedule.StartDate, schedule.Picks, schedule.TotalSessions);
        var conflicts = await FindConflictsAsync(planned, room.RoomId, info.TeacherId, excludeClassId: null);
        if (conflicts.Count > 0 && !schedule.AllowConflicts)
            return new ClassOperationResult(ClassResult.ScheduleConflict, Conflicts: conflicts);

        var sessions = planned.Select((p, i) =>
        {
            var slot = slots[p.SlotNumber];
            return new ClassSession
            {
                Date = p.Date,
                Topic = $"Buổi {i + 1}",
                SlotId = slot.SlotId,
                SlotNumber = slot.SlotNumber,
                StartTime = slot.StartTime,
                EndTime = slot.EndTime,
                RoomId = room.RoomId,
                Room = room.Name
            };
        }).ToList();

        info.ClassId = 0;
        info.StartDate = planned[0].Date;
        info.EndDate = planned[^1].Date;
        info.TotalSessions = planned.Count;
        info.Capacity = room.Capacity is > 0 ? room.Capacity.Value : ClassStatusRules.DefaultCapacity;
        info.Semester = null;
        info.Status = ClassStatusRules.Compute(info.StartDate, info.EndDate, Today, ClassStatusRules.NotStarted);
        await _repo.AddAsync(info, sessions);

        // Trả kèm danh sách trùng (nếu đã xác nhận tạo dù trùng) để báo lại cho người dùng.
        return new ClassOperationResult(ClassResult.Success, info.ClassId, conflicts);
    }

    /// <summary>
    /// Sửa thông tin lớp (không sinh lại lịch, không chọn trạng thái). Sức chứa không nhỏ hơn số SV đang học;
    /// đổi GV thì GV mới không được trùng ca với các buổi từ hôm nay trở đi.
    /// </summary>
    public async Task<ClassOperationResult> UpdateAsync(ClassRoom info)
    {
        var existing = await _repo.GetByIdAsync(info.ClassId);
        if (existing == null)
            return ClassOperationResult.Fail(ClassResult.NotFound);

        Normalize(info);
        var invalid = await ValidateInfoAsync(info, excludeClassId: info.ClassId);
        if (invalid != null)
            return ClassOperationResult.Fail(invalid.Value);

        if (info.Capacity < await _repo.CountActiveStudentsAsync(info.ClassId))
            return ClassOperationResult.Fail(ClassResult.CapacityBelowEnrolled);

        if (info.TeacherId != null && info.TeacherId != existing.TeacherId)
        {
            var upcoming = await _repo.GetSessionSlotsFromAsync(info.ClassId, Today);
            var conflicts = await FindConflictsAsync(upcoming, roomId: null, info.TeacherId, excludeClassId: info.ClassId);
            if (conflicts.Count > 0)
                return new ClassOperationResult(ClassResult.ScheduleConflict, info.ClassId, conflicts);
        }

        existing.Code = info.Code;
        existing.Name = info.Name;
        existing.MajorId = info.MajorId;
        existing.SubjectId = info.SubjectId;
        existing.TeacherId = info.TeacherId;
        existing.Capacity = info.Capacity;
        existing.Semester = info.Semester;
        existing.Status = ClassStatusRules.Compute(existing.StartDate, existing.EndDate, Today, existing.Status);
        await _repo.UpdateAsync(existing);
        return new ClassOperationResult(ClassResult.Success, existing.ClassId);
    }

    /// <summary>Xóa lớp kèm buổi học khi lớp chưa có SV, bài tập, thông báo hay điểm danh; ngược lại chặn.</summary>
    public async Task<ClassResult> DeleteAsync(int classId)
    {
        var classRoom = await _repo.GetByIdAsync(classId);
        if (classRoom == null)
            return ClassResult.NotFound;

        if (await _repo.HasRelatedDataAsync(classId))
            return ClassResult.InUse;

        await _repo.DeleteAsync(classRoom);
        return ClassResult.Success;
    }

    /// <summary>Buổi cần đổi lịch; trạng thái lớp tự tính theo ngày (lớp đã qua buổi cuối là Đã đóng).</summary>
    public async Task<ClassSessionEditDto?> GetSessionAsync(int sessionId)
    {
        var session = await _repo.GetSessionEditAsync(sessionId);
        if (session == null)
            return null;
        var classRoom = await _repo.GetByIdAsync(session.ClassId);
        return classRoom == null ? session
            : session with { ClassStatus = ClassStatusRules.Compute(classRoom.StartDate, classRoom.EndDate, Today, classRoom.Status) };
    }

    /// <summary>
    /// Đổi lịch 1 buổi: không đổi buổi đã điểm danh hoặc lớp đã đóng; ca/phòng/lý do bắt buộc;
    /// không trùng phòng/GV (trừ chính buổi đó). Sau khi đổi gửi thông báo tới SV của lớp –
    /// gửi lỗi thì lịch vẫn giữ thay đổi.
    /// </summary>
    public async Task<ClassOperationResult> RescheduleAsync(int actorUserId, RescheduleRequest request)
    {
        var session = await GetSessionAsync(request.SessionId);
        if (session == null)
            return ClassOperationResult.Fail(ClassResult.NotFound);

        if (session.HasAttendance || session.ClassStatus == ClassStatusRules.Closed)
            return new ClassOperationResult(ClassResult.SessionLocked, session.ClassId);

        var reason = (request.Reason ?? "").Trim();
        var slot = await _repo.GetSlotAsync(request.SlotNumber);
        var room = await _repo.GetRoomAsync(request.RoomId);
        if (reason.Length == 0 || slot == null || room == null)
            return new ClassOperationResult(ClassResult.InvalidSchedule, session.ClassId);

        var classRoom = await _repo.GetByIdAsync(session.ClassId);
        var newDate = request.NewDate.Date;
        var busy = await _repo.GetBusyAsync(room.RoomId, classRoom?.TeacherId, newDate, newDate, excludeSessionId: session.SessionId);
        var conflicts = busy.Where(b => b.SlotNumber == slot.SlotNumber).ToList();
        if (conflicts.Count > 0)
            return new ClassOperationResult(ClassResult.ScheduleConflict, session.ClassId, conflicts);

        // Ngày lớp = buổi đầu và buổi cuối sau khi đổi: quy tắc nghiệp vụ nên service tự tính.
        var dates = await _repo.GetOtherSessionDatesAsync(session.ClassId, session.SessionId);
        dates.Add(newDate);
        await _repo.RescheduleAsync(session.SessionId, newDate, slot, room, dates.Min(), dates.Max());

        var sent = await NotifyStudentsAsync(actorUserId, session, newDate, slot, room, reason);
        return new ClassOperationResult(ClassResult.Success, session.ClassId, NotificationSent: sent);
    }

    private async Task<ClassResult?> ValidateInfoAsync(ClassRoom info, int excludeClassId)
    {
        if (await _repo.CodeExistsAsync(info.Code, excludeClassId))
            return ClassResult.DuplicateCode;

        if (info.MajorId is not int majorId || !await _repo.MajorExistsAsync(majorId))
            return ClassResult.MajorNotFound;

        // Chọn ngành trước: môn phải thuộc đúng ngành (2 ngành có thể có môn trùng tên khác chương trình).
        var subjectMajorId = await _repo.GetSubjectMajorIdAsync(info.SubjectId);
        if (subjectMajorId == null)
            return ClassResult.SubjectNotFound;
        if (subjectMajorId != majorId)
            return ClassResult.SubjectNotInMajor;

        if (info.TeacherId is int teacherId)
        {
            var teacher = await _repo.GetUserAsync(teacherId);
            if (teacher == null || teacher.Role != Roles.Teacher || teacher.Status != UserStatuses.Active)
                return ClassResult.InvalidTeacher;
        }
        return null;
    }

    private async Task<List<ScheduleConflictDto>> FindConflictsAsync(IReadOnlyList<PlannedSession> planned, int? roomId, int? teacherId, int? excludeClassId)
    {
        if (planned.Count == 0 || (roomId == null && teacherId == null))
            return [];

        var wanted = planned.Select(p => (p.Date.Date, p.SlotNumber)).ToHashSet();
        var busy = await _repo.GetBusyAsync(roomId, teacherId, planned.Min(p => p.Date), planned.Max(p => p.Date), excludeClassId);
        return busy.Where(b => wanted.Contains((b.Date.Date, b.SlotNumber))).ToList();
    }

    private async Task<bool> NotifyStudentsAsync(int actorUserId, ClassSessionEditDto session, DateTime newDate, Slot slot, Room room, string reason)
    {
        var oldText = session.SlotNumber == null
            ? session.Date.ToString("dd/MM/yyyy")
            : $"{session.Date:dd/MM/yyyy} (Ca {session.SlotNumber}{(session.RoomName == null ? "" : ", phòng " + session.RoomName)})";
        var form = new AnnouncementFormViewModel
        {
            Title = $"Đổi lịch buổi {session.Number} lớp {session.ClassCode}",
            Body = $"Buổi {session.Number} của lớp {session.ClassCode} chuyển từ {oldText} sang {newDate:dd/MM/yyyy} "
                   + $"({slot.Label} {slot.StartTime:HH\\:mm}–{slot.EndTime:HH\\:mm}, phòng {room.Name}). Lý do: {reason}.",
            Audience = "Class",
            TargetId = session.ClassId
        };

        try
        {
            var result = await _announcements.SendAsync(actorUserId, admin: true, form);
            return result.Succeeded;
        }
        catch (Exception ex)
        {
            // Lịch đã đổi xong; lỗi gửi thông báo không được làm mất thay đổi đó.
            _logger.LogWarning(ex, "Không gửi được thông báo đổi lịch buổi {SessionId}", session.SessionId);
            return false;
        }
    }

    private static void Normalize(ClassRoom info)
    {
        info.Code = (info.Code ?? "").Trim().ToUpperInvariant();
        info.Name = string.IsNullOrWhiteSpace(info.Name) ? null : info.Name.Trim();
        info.Semester = string.IsNullOrWhiteSpace(info.Semester) ? null : info.Semester.Trim();
    }
}
