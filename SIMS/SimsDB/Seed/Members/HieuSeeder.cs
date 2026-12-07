using SIMS.Models;
using SIMS.Services;
using SIMS.SimsDB.Entities;

namespace SIMS.SimsDB.Seed.Members;

// Dữ liệu demo của HIẾU: ngành, môn (có tiên quyết để tham khảo), 1 lớp có lịch học
// và sinh viên demo để thử xếp lớp (đúng ngành / khác ngành / tài khoản ngừng hoạt động).
// Mã có tiền tố "H-" để không đụng dữ liệu của DbSeeder và của thành viên khác.
public class HieuSeeder : ISeeder
{
    public int Order => 100;

    public void Seed(SimsDbContext db)
    {
        var se = EnsureMajor(db, "H-SE", "Kỹ thuật phần mềm (demo)", "Ngành demo để thử môn học và ghi danh");
        var ai = EnsureMajor(db, "H-AI", "Trí tuệ nhân tạo (demo)", "Ngành demo thứ hai");

        // Chuỗi tiên quyết: PRF192 → PRO192 → CSD201.
        var prf = EnsureSubject(db, "H-PRF192", "Lập trình cơ bản", 3, se, null);
        var pro = EnsureSubject(db, "H-PRO192", "Lập trình hướng đối tượng", 3, se, prf);
        EnsureSubject(db, "H-CSD201", "Cấu trúc dữ liệu và giải thuật", 3, se, pro);
        EnsureSubject(db, "H-SWE201", "Nhập môn kỹ thuật phần mềm", 3, se, null);
        EnsureSubject(db, "H-AIL303", "Học máy cơ bản", 3, ai, null);

        // Lớp demo: Ca 6 Thứ 2 + Thứ 5, 15 buổi từ 04/01/2027 (ngoài lịch seed tháng 12/2026).
        EnsureClass(db, "H-CLS01", "Lập trình cơ bản – lớp demo", prf, se, new DateTime(2027, 1, 4),
            [new SchedulePick { Day = DayOfWeek.Monday, SlotNumber = 6 }, new SchedulePick { Day = DayOfWeek.Thursday, SlotNumber = 6 }], 15);

        // Sinh viên demo cho Ghi danh (mật khẩu 123456), chưa xếp vào lớp nào.
        EnsureStudents(db, se, ai);
    }

    private static readonly (string Code, string Name, bool InSe, string Status)[] DemoStudents =
    [
        ("HS0001", "Lê Minh Anh", true, UserStatuses.Active),
        ("HS0002", "Phạm Gia Bảo", true, UserStatuses.Active),
        ("HS0003", "Ngô Thùy Chi", true, UserStatuses.Active),
        ("HS0004", "Đỗ Quốc Dũng", true, UserStatuses.Active),
        ("HS0005", "Vũ Hải Hà", true, UserStatuses.Active),
        ("HS0006", "Trịnh Văn Khoa", true, UserStatuses.Inactive),
        ("HS0007", "Bùi Thanh Lam", false, UserStatuses.Active),
        ("HS0008", "Mai Đức Long", false, UserStatuses.Active)
    ];

    private static void EnsureStudents(SimsDbContext db, int seMajorId, int aiMajorId)
    {
        var codes = DemoStudents.Select(s => s.Code).ToList();
        var emails = codes.Select(c => c.ToLowerInvariant() + "@sims.edu").ToList();
        var taken = db.Users.Where(u => codes.Contains(u.StudentCode!) || emails.Contains(u.Email))
            .Select(u => new { u.StudentCode, u.Email }).ToList();
        var missing = DemoStudents.Where(s => !taken.Any(t => t.StudentCode == s.Code || t.Email == s.Code.ToLowerInvariant() + "@sims.edu")).ToList();
        if (missing.Count == 0)
            return;

        var password = BCrypt.Net.BCrypt.HashPassword("123456");
        db.Users.AddRange(missing.Select(s => new User
        {
            StudentCode = s.Code, FullName = s.Name, Email = s.Code.ToLowerInvariant() + "@sims.edu", HashPassword = password,
            Role = Roles.Student, Status = s.Status, MajorId = s.InSe ? seMajorId : aiMajorId
        }));
        db.SaveChanges();
    }

    // Lớp kèm buổi học đủ 2 bộ cột lịch. Bỏ qua (không lỗi) khi chưa có GV/phòng/ca, hoặc lịch trùng lớp khác.
    private static void EnsureClass(SimsDbContext db, string code, string name, int subjectId, int majorId,
        DateTime startDate, IReadOnlyCollection<SchedulePick> picks, int totalSessions)
    {
        if (db.ClassRooms.Any(c => c.Code == code))
            return;

        var teacher = db.Users.Where(u => u.Role == Roles.Teacher && u.Status == UserStatuses.Active).OrderBy(u => u.UserId).FirstOrDefault();
        var room = db.Rooms.OrderByDescending(r => r.Name).FirstOrDefault();
        var slots = db.Slots.ToDictionary(s => s.SlotNumber);
        if (teacher == null || room == null || picks.Any(p => !slots.ContainsKey(p.SlotNumber)))
            return;

        var planned = ClassScheduleGenerator.Generate(startDate, picks, totalSessions);
        var firstDate = planned[0].Date;
        var lastDate = planned[^1].Date;
        var taken = (from s in db.ClassSessions
                     join c in db.ClassRooms on s.ClassId equals c.ClassId
                     where s.Date >= firstDate && s.Date <= lastDate && (s.RoomId == room.RoomId || c.TeacherId == teacher.UserId)
                     select new { s.Date, s.SlotNumber }).ToList();
        if (planned.Any(p => taken.Any(t => t.Date.Date == p.Date && t.SlotNumber == p.SlotNumber)))
            return;

        var classRoom = new ClassRoom
        {
            Code = code, Name = name, SubjectId = subjectId, MajorId = majorId, TeacherId = teacher.UserId,
            Capacity = 30, Status = 0, StartDate = firstDate, EndDate = lastDate, TotalSessions = planned.Count
        };
        db.ClassRooms.Add(classRoom);
        db.SaveChanges();

        db.ClassSessions.AddRange(planned.Select((p, i) => new ClassSession
        {
            ClassId = classRoom.ClassId, Date = p.Date, Topic = $"Buổi {i + 1}",
            SlotId = slots[p.SlotNumber].SlotId, SlotNumber = p.SlotNumber,
            StartTime = slots[p.SlotNumber].StartTime, EndTime = slots[p.SlotNumber].EndTime,
            RoomId = room.RoomId, Room = room.Name
        }));
        db.SaveChanges();
    }

    private static int EnsureMajor(SimsDbContext db, string code, string name, string description)
    {
        var major = db.Majors.FirstOrDefault(m => m.Code == code);
        if (major == null)
        {
            major = new Major { Code = code, Name = name, Description = description };
            db.Majors.Add(major);
            db.SaveChanges();
        }
        return major.MajorId;
    }

    // Môn mới luôn kèm 1 dòng majors_subjects khớp Subject.MajorId (nguồn ngành–môn đã chốt).
    private static int EnsureSubject(SimsDbContext db, string code, string name, int credits, int majorId, int? prerequisiteId)
    {
        var subject = db.Subjects.FirstOrDefault(s => s.Code == code);
        if (subject == null)
        {
            subject = new Subject { Code = code, Name = name, Credits = credits, MajorId = majorId, PrerequisiteId = prerequisiteId };
            db.Subjects.Add(subject);
            db.SaveChanges();
        }

        if (!db.MajorSubjects.Any(ms => ms.SubjectId == subject.SubjectId && ms.MajorId == subject.MajorId))
        {
            db.MajorSubjects.Add(new MajorSubject { MajorId = subject.MajorId, SubjectId = subject.SubjectId });
            db.SaveChanges();
        }
        return subject.SubjectId;
    }
}
