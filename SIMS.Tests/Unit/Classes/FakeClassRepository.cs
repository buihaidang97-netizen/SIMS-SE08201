using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Tests.Unit.Classes;

/// <summary>Repository giả trong RAM để test ClassService độc lập với database.</summary>
internal sealed class FakeClassRepository : IClassRepository, IClassLookupRepository
{
    public List<ClassRoom> Classes { get; } = [];
    public List<ClassSession> Sessions { get; } = [];
    public HashSet<int> MajorIds { get; } = [1, 2];
    public Dictionary<int, int> SubjectMajors { get; } = new() { [10] = 1, [20] = 2 };
    public Dictionary<int, User> Users { get; } = new()
    {
        [100] = new User { UserId = 100, Role = Roles.Teacher, Status = UserStatuses.Active, FullName = "GV A" },
        [101] = new User { UserId = 101, Role = Roles.Teacher, Status = UserStatuses.Active, FullName = "GV B" },
        [102] = new User { UserId = 102, Role = Roles.Teacher, Status = UserStatuses.Inactive, FullName = "GV nghỉ" },
        [200] = new User { UserId = 200, Role = Roles.Student, Status = UserStatuses.Active, FullName = "SV" }
    };
    public Dictionary<int, Room> Rooms { get; } = new()
    {
        [1] = new Room { RoomId = 1, Name = "P101", Capacity = 60 },
        [2] = new Room { RoomId = 2, Name = "P102", Capacity = null }
    };
    public List<Slot> Slots { get; } = Enumerable.Range(1, 6)
        .Select(i => new Slot { SlotId = i * 10, SlotNumber = i, StartTime = new TimeOnly(6 + i, 0), EndTime = new TimeOnly(7 + i, 30), Label = $"Ca {i}" })
        .ToList();
    public Dictionary<int, int> ActiveStudents { get; } = [];
    public HashSet<int> ClassesWithData { get; } = [];
    public HashSet<int> SessionsWithAttendance { get; } = [];

    public int AddCalls { get; private set; }
    public int UpdateCalls { get; private set; }
    public int DeleteCalls { get; private set; }
    public int RescheduleCalls { get; private set; }
    public int BusyCalls { get; private set; }
    public DateTime? LastListToday { get; private set; }
    public IReadOnlyList<ClassSession> LastAddedSessions { get; private set; } = [];

    private int _nextClassId = 1;
    private int _nextSessionId = 1;

    /// <summary>Tạo sẵn 1 lớp khác có 1 buổi (để thử trùng phòng / trùng GV).</summary>
    public ClassRoom SeedClass(string code, int? teacherId, DateTime date, int slot, int roomId, int status = 1)
    {
        var classRoom = new ClassRoom { ClassId = _nextClassId++, Code = code, SubjectId = 10, MajorId = 1, TeacherId = teacherId, Capacity = 30, Semester = "2026.1", Status = status };
        Classes.Add(classRoom);
        Sessions.Add(new ClassSession { SessionId = _nextSessionId++, ClassId = classRoom.ClassId, Date = date, SlotNumber = slot, RoomId = roomId, Room = Rooms[roomId].Name });
        return classRoom;
    }

    /// <summary>Đặt sẵn danh sách trả về (test bộ lọc); null thì dựng từ Classes.</summary>
    public List<ClassListItemDto>? ListResult { get; set; }

    public Task<List<ClassListItemDto>> GetListAsync(DateTime today)
    {
        LastListToday = today;
        if (ListResult != null) return Task.FromResult(ListResult.ToList());
        return Task.FromResult(Classes.Select(c => new ClassListItemDto(c.ClassId, c.Code, c.Name, "Ngành", "SUB", "Môn", null, 0,
            c.Capacity, c.Semester, c.Status, 0, c.TotalSessions, c.StartDate, c.EndDate)).ToList());
    }

    public Task<ClassDetailDto?> GetDetailAsync(int classId)
    {
        var c = Classes.FirstOrDefault(x => x.ClassId == classId);
        return Task.FromResult(c == null ? null : new ClassDetailDto(c.ClassId, c.Code, c.Name, "Ngành", "SUB", "Môn", null,
            c.Capacity, c.Semester, c.Status, c.StartDate, c.EndDate, c.TotalSessions, [], []));
    }
    public Task<ClassRoom?> GetByIdAsync(int classId) => Task.FromResult(Classes.FirstOrDefault(c => c.ClassId == classId));
    public Task<ClassFormOptions> GetFormOptionsAsync() => Task.FromResult(ClassFormOptions.Empty);

    public Task<bool> CodeExistsAsync(string code, int excludeClassId = 0) =>
        Task.FromResult(Classes.Any(c => c.ClassId != excludeClassId && string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase)));

    public Task<bool> MajorExistsAsync(int majorId) => Task.FromResult(MajorIds.Contains(majorId));
    public Task<int?> GetSubjectMajorIdAsync(int subjectId) => Task.FromResult(SubjectMajors.TryGetValue(subjectId, out var m) ? (int?)m : null);
    public Task<User?> GetUserAsync(int userId) => Task.FromResult(Users.GetValueOrDefault(userId));
    public Task<Room?> GetRoomAsync(int roomId) => Task.FromResult(Rooms.GetValueOrDefault(roomId));
    public Task<Slot?> GetSlotAsync(int slotNumber) => Task.FromResult(Slots.FirstOrDefault(s => s.SlotNumber == slotNumber));
    public Task<List<Slot>> GetSlotsAsync() => Task.FromResult(Slots.ToList());

    public Task<List<ScheduleConflictDto>> GetBusyAsync(int? roomId, int? teacherId, DateTime fromDate, DateTime toDate,
        int? excludeClassId = null, int? excludeSessionId = null)
    {
        BusyCalls++;
        var result = (from s in Sessions
                      join c in Classes on s.ClassId equals c.ClassId
                      where s.Date >= fromDate.Date && s.Date <= toDate.Date && s.SlotNumber != null
                            && s.ClassId != excludeClassId && s.SessionId != excludeSessionId
                      let sameRoom = roomId != null && s.RoomId == roomId
                      let sameTeacher = teacherId != null && c.TeacherId == teacherId
                      where sameRoom || sameTeacher
                      select new ScheduleConflictDto(s.Date, s.SlotNumber!.Value, c.Code, sameRoom ? "Trùng phòng" : "Trùng giảng viên"))
            .ToList();
        return Task.FromResult(result);
    }

    public Task<int> CountActiveStudentsAsync(int classId) => Task.FromResult(ActiveStudents.GetValueOrDefault(classId));

    public Task<List<PlannedSession>> GetSessionSlotsFromAsync(int classId, DateTime fromDate) =>
        Task.FromResult(Sessions.Where(s => s.ClassId == classId && s.Date >= fromDate.Date && s.SlotNumber != null)
            .Select(s => new PlannedSession(s.Date, s.SlotNumber!.Value)).ToList());

    public Task<bool> HasRelatedDataAsync(int classId) => Task.FromResult(ClassesWithData.Contains(classId));

    public Task AddAsync(ClassRoom classRoom, IReadOnlyList<ClassSession> sessions)
    {
        AddCalls++;
        classRoom.ClassId = _nextClassId++;
        Classes.Add(classRoom);
        foreach (var s in sessions)
        {
            s.ClassId = classRoom.ClassId;
            s.SessionId = _nextSessionId++;
        }
        Sessions.AddRange(sessions);
        LastAddedSessions = sessions;
        return Task.CompletedTask;
    }

    public Task UpdateAsync(ClassRoom classRoom)
    {
        UpdateCalls++;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(ClassRoom classRoom)
    {
        DeleteCalls++;
        Classes.Remove(classRoom);
        Sessions.RemoveAll(s => s.ClassId == classRoom.ClassId);
        return Task.CompletedTask;
    }

    public Task<ClassSessionEditDto?> GetSessionEditAsync(int sessionId)
    {
        var s = Sessions.FirstOrDefault(x => x.SessionId == sessionId);
        if (s == null)
            return Task.FromResult<ClassSessionEditDto?>(null);
        var c = Classes.First(x => x.ClassId == s.ClassId);
        return Task.FromResult<ClassSessionEditDto?>(new ClassSessionEditDto(s.SessionId, c.ClassId, c.Code, 1, s.Date, s.SlotNumber,
            s.RoomId, s.Room, c.Status, SessionsWithAttendance.Contains(s.SessionId)));
    }

    public Task<List<DateTime>> GetOtherSessionDatesAsync(int classId, int excludeSessionId) =>
        Task.FromResult(Sessions.Where(s => s.ClassId == classId && s.SessionId != excludeSessionId).Select(s => s.Date).ToList());

    public Task RescheduleAsync(int sessionId, DateTime newDate, Slot slot, Room room, DateTime classStartDate, DateTime classEndDate)
    {
        RescheduleCalls++;
        var classRoom = Classes.First(c => c.ClassId == Sessions.First(x => x.SessionId == sessionId).ClassId);
        classRoom.StartDate = classStartDate;
        classRoom.EndDate = classEndDate;
        var s = Sessions.First(x => x.SessionId == sessionId);
        s.Date = newDate;
        s.SlotId = slot.SlotId;
        s.SlotNumber = slot.SlotNumber;
        s.StartTime = slot.StartTime;
        s.EndTime = slot.EndTime;
        s.RoomId = room.RoomId;
        s.Room = room.Name;
        return Task.CompletedTask;
    }
}
