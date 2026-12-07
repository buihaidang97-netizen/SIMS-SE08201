using Microsoft.EntityFrameworkCore;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

public class ClassRepository : IClassRepository
{
    private const string ActiveEnrollment = "Active";
    private readonly SimsDbContext _db;

    public ClassRepository(SimsDbContext db)
    {
        _db = db;
    }

    public Task<List<ClassListItemDto>> GetListAsync(DateTime today) =>
        (from c in _db.ClassRooms.AsNoTracking()
         join s in _db.Subjects.AsNoTracking() on c.SubjectId equals s.SubjectId
         // Lớp cũ chưa lưu MajorId thì lấy ngành của môn (giống trang chi tiết).
         join m in _db.Majors.AsNoTracking() on c.MajorId ?? s.MajorId equals m.MajorId into majors
         from m in majors.DefaultIfEmpty()
         join t in _db.Users.AsNoTracking() on c.TeacherId equals (int?)t.UserId into teachers
         from t in teachers.DefaultIfEmpty()
         orderby c.Code
         select new ClassListItemDto(
             c.ClassId, c.Code, c.Name,
             m == null ? "—" : m.Name,
             s.Code, s.Name,
             t == null ? null : t.FullName,
             _db.Enrollments.Count(e => e.ClassId == c.ClassId && e.Status == ActiveEnrollment),
             c.Capacity, c.Semester, c.Status,
             _db.ClassSessions.Count(cs => cs.ClassId == c.ClassId && cs.Date < today),
             _db.ClassSessions.Count(cs => cs.ClassId == c.ClassId),
             c.StartDate, c.EndDate,
             m == null ? 0 : m.MajorId, s.SubjectId))
        .ToListAsync();

    public async Task<ClassDetailDto?> GetDetailAsync(int classId)
    {
        var head = await (from c in _db.ClassRooms.AsNoTracking()
                          where c.ClassId == classId
                          join s in _db.Subjects.AsNoTracking() on c.SubjectId equals s.SubjectId
                          // Lớp cũ chưa lưu MajorId thì lấy ngành của môn.
                          join m in _db.Majors.AsNoTracking() on c.MajorId ?? s.MajorId equals m.MajorId into majors
                          from m in majors.DefaultIfEmpty()
                          join t in _db.Users.AsNoTracking() on c.TeacherId equals (int?)t.UserId into teachers
                          from t in teachers.DefaultIfEmpty()
                          select new { c, SubjectCode = s.Code, SubjectName = s.Name, MajorCode = m == null ? null : m.Code, MajorName = m == null ? "—" : m.Name, TeacherName = t == null ? null : t.FullName })
            .FirstOrDefaultAsync();
        if (head == null)
            return null;

        var students = await (from e in _db.Enrollments.AsNoTracking()
                              where e.ClassId == classId && e.Status == ActiveEnrollment
                              join u in _db.Users.AsNoTracking() on e.UserId equals u.UserId
                              orderby u.FullName
                              select new ClassStudentDto(u.UserId, u.StudentCode, u.FullName, u.Email))
            .ToListAsync();

        var sessions = await _db.ClassSessions.AsNoTracking()
            .Where(s => s.ClassId == classId)
            .OrderBy(s => s.Date).ThenBy(s => s.SlotNumber)
            .Select(s => new
            {
                s.SessionId, s.Date, s.SlotNumber, s.StartTime, s.EndTime, s.Room,
                HasAttendance = _db.Attendances.Any(a => a.ClassSessionId == s.SessionId)
            })
            .ToListAsync();

        var room = head.c;
        return new ClassDetailDto(room.ClassId, room.Code, room.Name, head.MajorName, head.SubjectCode, head.SubjectName,
            head.TeacherName, room.Capacity, room.Semester, room.Status, room.StartDate, room.EndDate, sessions.Count, students,
            sessions.Select((s, i) => new ClassSessionDto(s.SessionId, i + 1, s.Date, s.SlotNumber, s.StartTime, s.EndTime, s.Room, s.HasAttendance)).ToList(),
            head.MajorCode);
    }

    public Task<ClassRoom?> GetByIdAsync(int classId) =>
        _db.ClassRooms.FirstOrDefaultAsync(c => c.ClassId == classId);

    public async Task<ClassFormOptions> GetFormOptionsAsync()
    {
        var majors = await _db.Majors.AsNoTracking().OrderBy(m => m.Code)
            .Select(m => new ClassOptionDto(m.MajorId, m.Code + " — " + m.Name)).ToListAsync();
        var subjects = await _db.Subjects.AsNoTracking().OrderBy(s => s.Code)
            .Select(s => new ClassSubjectOptionDto(s.SubjectId, s.Code + " — " + s.Name, s.MajorId)).ToListAsync();
        var teachers = await _db.Users.AsNoTracking()
            .Where(u => u.Role == Roles.Teacher && u.Status == UserStatuses.Active)
            .OrderBy(u => u.FullName)
            .Select(u => new ClassOptionDto(u.UserId, u.FullName + " (" + u.Email + ")")).ToListAsync();
        var rooms = await _db.Rooms.AsNoTracking().OrderBy(r => r.Name)
            .Select(r => new ClassRoomOptionDto(r.RoomId,
                r.Name + (r.Capacity == null ? "" : " · " + r.Capacity + " chỗ") + (r.Location == null ? "" : " · " + r.Location),
                r.Capacity)).ToListAsync();
        var slots = await _db.Slots.AsNoTracking().OrderBy(s => s.SlotNumber)
            .Select(s => new ClassSlotDto(s.SlotNumber, s.Label, s.StartTime, s.EndTime)).ToListAsync();
        return new ClassFormOptions(majors, subjects, teachers, rooms, slots);
    }

    // So sánh không phân biệt hoa/thường để InMemory hành xử giống collation SQL Server.
    public Task<bool> CodeExistsAsync(string code, int excludeClassId = 0)
    {
        var normalized = code.ToUpper();
        return _db.ClassRooms.AnyAsync(c => c.ClassId != excludeClassId && c.Code.ToUpper() == normalized);
    }

    public Task<bool> MajorExistsAsync(int majorId) => _db.Majors.AnyAsync(m => m.MajorId == majorId);

    public Task<int?> GetSubjectMajorIdAsync(int subjectId) =>
        _db.Subjects.Where(s => s.SubjectId == subjectId).Select(s => (int?)s.MajorId).FirstOrDefaultAsync();

    public Task<User?> GetUserAsync(int userId) => _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == userId);

    public Task<Room?> GetRoomAsync(int roomId) => _db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.RoomId == roomId);

    public Task<Slot?> GetSlotAsync(int slotNumber) => _db.Slots.AsNoTracking().FirstOrDefaultAsync(s => s.SlotNumber == slotNumber);

    public Task<List<Slot>> GetSlotsAsync() => _db.Slots.AsNoTracking().OrderBy(s => s.SlotNumber).ToListAsync();

    public async Task<List<ScheduleConflictDto>> GetBusyAsync(int? roomId, int? teacherId, DateTime from, DateTime to,
        int? excludeClassId = null, int? excludeSessionId = null)
    {
        if (roomId == null && teacherId == null)
            return [];

        // Buổi cũ có thể chỉ có tên phòng (cột Room) mà thiếu RoomId: so cả hai để không bỏ sót.
        var roomName = roomId == null ? null
            : await _db.Rooms.Where(r => r.RoomId == roomId).Select(r => r.Name).FirstOrDefaultAsync();
        var fromDate = from.Date;
        var toDate = to.Date;

        var rows = await (from s in _db.ClassSessions.AsNoTracking()
                          join c in _db.ClassRooms.AsNoTracking() on s.ClassId equals c.ClassId
                          where s.Date >= fromDate && s.Date <= toDate && s.SlotNumber != null
                                && (excludeClassId == null || s.ClassId != excludeClassId)
                                && (excludeSessionId == null || s.SessionId != excludeSessionId)
                          let sameRoom = roomId != null && (s.RoomId == roomId || (roomName != null && s.Room == roomName))
                          let sameTeacher = teacherId != null && c.TeacherId == teacherId
                          where sameRoom || sameTeacher
                          orderby s.Date, s.SlotNumber
                          select new { s.Date, Slot = s.SlotNumber!.Value, c.Code, sameRoom })
            .ToListAsync();

        return rows.Select(r => new ScheduleConflictDto(r.Date.Date, r.Slot, r.Code, r.sameRoom ? "Trùng phòng" : "Trùng giảng viên")).ToList();
    }

    public Task<int> CountActiveStudentsAsync(int classId) =>
        _db.Enrollments.CountAsync(e => e.ClassId == classId && e.Status == ActiveEnrollment);

    public async Task<List<PlannedSession>> GetSessionSlotsFromAsync(int classId, DateTime fromDate)
    {
        var rows = await _db.ClassSessions.AsNoTracking()
            .Where(s => s.ClassId == classId && s.Date >= fromDate.Date && s.SlotNumber != null)
            .OrderBy(s => s.Date).ThenBy(s => s.SlotNumber)
            .Select(s => new { s.Date, Slot = s.SlotNumber!.Value })
            .ToListAsync();
        return rows.Select(r => new PlannedSession(r.Date.Date, r.Slot)).ToList();
    }

    // Mọi bảng có FK Restrict tới lớp (trừ class_sessions – được xóa kèm khi lớp chưa có dữ liệu).
    public async Task<bool> HasRelatedDataAsync(int classId) =>
        await _db.Enrollments.AnyAsync(e => e.ClassId == classId)
        || await _db.Assignments.AnyAsync(a => a.ClassId == classId)
        || await _db.Announcements.AnyAsync(a => a.ClassId == classId)
        || await _db.AssignmentNotificationEvents.AnyAsync(e => e.ClassRoomId == classId)
        || await _db.StudentNotifications.AnyAsync(n => n.ClassRoomId == classId)
        || await (from a in _db.Attendances
                  join s in _db.ClassSessions on a.ClassSessionId equals s.SessionId
                  where s.ClassId == classId
                  select a).AnyAsync();

    public Task AddAsync(ClassRoom classRoom, IReadOnlyList<ClassSession> sessions) => InTransactionAsync(async () =>
    {
        _db.ClassRooms.Add(classRoom);
        await _db.SaveChangesAsync();

        foreach (var session in sessions)
            session.ClassId = classRoom.ClassId;
        _db.ClassSessions.AddRange(sessions);
        await _db.SaveChangesAsync();
    });

    public async Task UpdateAsync(ClassRoom classRoom)
    {
        _db.ClassRooms.Update(classRoom);
        await _db.SaveChangesAsync();
    }

    public Task DeleteAsync(ClassRoom classRoom) => InTransactionAsync(async () =>
    {
        var sessions = await _db.ClassSessions.Where(s => s.ClassId == classRoom.ClassId).ToListAsync();
        _db.ClassSessions.RemoveRange(sessions);
        _db.ClassRooms.Remove(classRoom);
        await _db.SaveChangesAsync();
    });

    public async Task<ClassSessionEditDto?> GetSessionEditAsync(int sessionId)
    {
        var row = await (from s in _db.ClassSessions.AsNoTracking()
                         where s.SessionId == sessionId
                         join c in _db.ClassRooms.AsNoTracking() on s.ClassId equals c.ClassId
                         select new
                         {
                             s.SessionId, s.ClassId, c.Code, s.Date, s.SlotNumber, s.RoomId, s.Room, c.Status,
                             HasAttendance = _db.Attendances.Any(a => a.ClassSessionId == s.SessionId),
                             Number = _db.ClassSessions.Count(o => o.ClassId == s.ClassId
                                 && (o.Date < s.Date || (o.Date == s.Date && (o.SlotNumber ?? 0) < (s.SlotNumber ?? 0))
                                     || (o.Date == s.Date && o.SlotNumber == s.SlotNumber && o.SessionId < s.SessionId))) + 1
                         }).FirstOrDefaultAsync();

        return row == null ? null
            : new ClassSessionEditDto(row.SessionId, row.ClassId, row.Code, row.Number, row.Date, row.SlotNumber,
                row.RoomId, row.Room, row.Status, row.HasAttendance);
    }

    // Cập nhật đủ 2 bộ cột lịch (SlotId/RoomId và SlotNumber/StartTime/EndTime/Room) và ngày bắt đầu/kết thúc lớp.
    public Task RescheduleAsync(int sessionId, DateTime newDate, Slot slot, Room room) => InTransactionAsync(async () =>
    {
        var session = await _db.ClassSessions.FirstAsync(s => s.SessionId == sessionId);
        session.Date = newDate.Date;
        session.SlotId = slot.SlotId;
        session.SlotNumber = slot.SlotNumber;
        session.StartTime = slot.StartTime;
        session.EndTime = slot.EndTime;
        session.RoomId = room.RoomId;
        session.Room = room.Name;
        await _db.SaveChangesAsync();

        var classRoom = await _db.ClassRooms.FirstAsync(c => c.ClassId == session.ClassId);
        var dates = await _db.ClassSessions.Where(s => s.ClassId == session.ClassId).Select(s => s.Date).ToListAsync();
        classRoom.StartDate = dates.Min();
        classRoom.EndDate = dates.Max();
        await _db.SaveChangesAsync();
    });

    // SQL Server: bọc trong giao dịch để lớp và các buổi luôn khớp. InMemory không hỗ trợ giao dịch nên chạy thẳng.
    private async Task InTransactionAsync(Func<Task> work)
    {
        if (!_db.Database.IsRelational())
        {
            await work();
            return;
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();
        await work();
        await transaction.CommitAsync();
    }
}
