using SIMS.Models;
using SIMS.Patterns.Observer;
using SIMS.SimsDB.Entities;

namespace SIMS.SimsDB.Seed.Members;

/// <summary>
/// Dữ liệu demo của ĐĂNG: bổ sung đủ tối thiểu 15 bản ghi cho mọi bảng (kể cả 6 bảng thông báo)
/// và làm phong phú dữ liệu cho Dashboard 3 vai trò (Admin, Teacher, Student) cùng bộ lọc /Users.
/// Mọi bản ghi đều idempotent (chạy lại nhiều lần không trùng).
/// </summary>
public class DangSeeder : ISeeder
{
    public int Order => 300;

    public void Seed(SimsDbContext db)
    {
        var majors = db.Majors.OrderBy(m => m.MajorId).ToList();
        var classes = db.ClassRooms.OrderBy(c => c.ClassId).ToList();
        var sessions = db.ClassSessions.OrderBy(s => s.SessionId).ToList();
        var assignments = db.Assignments.OrderBy(a => a.AssignmentId).ToList();
        if (majors.Count == 0 || classes.Count == 0)
            return;

        var admin = db.Users.FirstOrDefault(u => u.Role == Roles.Admin && u.Status == UserStatuses.Active);
        var mainTeacher = db.Users.FirstOrDefault(u => u.Email == "teacher@sims.edu")
            ?? db.Users.FirstOrDefault(u => u.Role == Roles.Teacher && u.Status == UserStatuses.Active);
        var mainStudent = db.Users.FirstOrDefault(u => u.Email == "an@sims.edu")
            ?? db.Users.FirstOrDefault(u => u.Role == Roles.Student && u.Status == UserStatuses.Active);
        if (admin == null || mainTeacher == null || mainStudent == null)
            return;

        var demoStudents = SeedDemoUsers(db, majors);
        var allActiveStudents = db.Users
            .Where(u => u.Role == Roles.Student && u.Status == UserStatuses.Active)
            .OrderBy(u => u.UserId)
            .ToList();

        SeedDemoEnrollments(db, mainTeacher.UserId, mainStudent.UserId, demoStudents, classes);
        SeedDemoAttendances(db, mainStudent.UserId, allActiveStudents, sessions);
        SeedDemoSubmissions(db, mainStudent.UserId, allActiveStudents, assignments);
        SeedAnnouncements(db, admin, mainTeacher, majors, classes, allActiveStudents, mainStudent.UserId);
        SeedAssignmentNotifications(db, assignments, allActiveStudents, mainStudent.UserId);
    }

    private static List<User> SeedDemoUsers(SimsDbContext db, List<Major> majors)
    {
        var existingEmails = db.Users.Select(u => u.Email).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existingCodes = db.Users.Where(u => u.StudentCode != null)
            .Select(u => u.StudentCode!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var specs = new (string Email, string FullName, string Role, string Status, string? Code, int MajorIdx)[]
        {
            // 3 Giảng viên Active
            ("demo.gv1@sims.edu", "Nguyễn Minh Tuấn", Roles.Teacher, UserStatuses.Active, null, 0),
            ("demo.gv2@sims.edu", "Trần Thu Hằng", Roles.Teacher, UserStatuses.Active, null, 1),
            ("demo.gv3@sims.edu", "Lê Quốc Bảo", Roles.Teacher, UserStatuses.Active, null, 2),
            // 6 Sinh viên Active phân bổ lệch ngành để biểu đồ Admin đa dạng
            ("demo.sv01@sims.edu", "Phạm Gia Huy", Roles.Student, UserStatuses.Active, "BH90001", 0),
            ("demo.sv02@sims.edu", "Nguyễn Khánh Linh", Roles.Student, UserStatuses.Active, "BH90002", 0),
            ("demo.sv03@sims.edu", "Vũ Hoàng Nam", Roles.Student, UserStatuses.Active, "BH90003", 0),
            ("demo.sv04@sims.edu", "Đỗ Thảo Vy", Roles.Student, UserStatuses.Active, "BH90004", 1),
            ("demo.sv05@sims.edu", "Bùi Anh Khoa", Roles.Student, UserStatuses.Active, "BH90005", 1),
            ("demo.sv06@sims.edu", "Hoàng Ngọc Anh", Roles.Student, UserStatuses.Active, "BH90006", 2),
            // 4 Sinh viên Pending (Chờ phê duyệt) để demo tab Phê duyệt đăng ký
            ("demo.pending1@sims.edu", "Trương Văn Đạt", Roles.Student, UserStatuses.Pending, "BH90007", 0),
            ("demo.pending2@sims.edu", "Lý Thị Mai Phương", Roles.Student, UserStatuses.Pending, "BH90008", 1),
            ("demo.pending3@sims.edu", "Ngô Quang Khải", Roles.Student, UserStatuses.Pending, "BH90009", 3),
            ("demo.pending4@sims.edu", "Đặng Bảo Trâm", Roles.Student, UserStatuses.Pending, "BH90010", 4),
            // 1 Sinh viên Inactive (Đã khóa trong hệ thống) để demo nút Mở khóa ở /Users
            ("demo.locked1@sims.edu", "Nguyễn Thành Công", Roles.Student, UserStatuses.Inactive, "BH90013", 1),
            // 2 Sinh viên Rejected để demo tự xóa sau 7 ngày ở /Users/Pending
            ("demo.rejected1@sims.edu", "Phan Hữu Nghĩa", Roles.Student, UserStatuses.Rejected, "BH90011", 2),
            ("demo.rejected2@sims.edu", "Võ Thanh Trúc", Roles.Student, UserStatuses.Rejected, "BH90012", 3)
        };

        string? passwordHash = null;
        var added = new List<User>();
        foreach (var s in specs)
        {
            if (existingEmails.Contains(s.Email) || (s.Code != null && existingCodes.Contains(s.Code)))
                continue;

            passwordHash ??= BCrypt.Net.BCrypt.HashPassword("123456");
            added.Add(new User
            {
                Email = s.Email,
                FullName = s.FullName,
                Role = s.Role,
                Status = s.Status,
                StudentCode = s.Code,
                MajorId = s.Role == Roles.Student ? majors[s.MajorIdx % majors.Count].MajorId : null,
                HashPassword = passwordHash
            });
        }

        if (added.Count > 0)
        {
            db.Users.AddRange(added);
            db.SaveChanges();
        }

        return db.Users
            .Where(u => u.Email.StartsWith("demo.sv") && u.Role == Roles.Student)
            .OrderBy(u => u.UserId)
            .ToList();
    }

    private static void SeedDemoEnrollments(
        SimsDbContext db,
        int mainTeacherId,
        int mainStudentId,
        List<User> demoStudents,
        List<ClassRoom> classes)
    {
        var existing = db.Enrollments
            .Select(e => new { e.UserId, e.ClassId })
            .ToHashSet();

        var teacherClasses = classes.Where(c => c.TeacherId == mainTeacherId).Take(6).ToList();
        var targets = new List<(int UserId, int ClassId)>();

        // Ghi danh an@sims.edu vào nhiều lớp của teacher@sims.edu để Dashboard SV & GV nhiều số liệu
        foreach (var cls in teacherClasses)
            targets.Add((mainStudentId, cls.ClassId));

        // Ghi danh sinh viên demo lệch số lượng theo từng lớp để biểu đồ sĩ số GV có độ cao khác nhau
        for (var i = 0; i < teacherClasses.Count; i++)
        {
            var count = Math.Min(demoStudents.Count, teacherClasses.Count - i);
            for (var j = 0; j < count; j++)
                targets.Add((demoStudents[j].UserId, teacherClasses[i].ClassId));
        }

        var toAdd = new List<Enrollment>();
        var baseDate = new DateTime(2026, 12, 1);
        var idx = 0;
        foreach (var pair in targets.Distinct())
        {
            if (existing.Contains(new { pair.UserId, pair.ClassId }))
                continue;

            toAdd.Add(new Enrollment
            {
                UserId = pair.UserId,
                ClassId = pair.ClassId,
                EnrolledAt = baseDate.AddHours(idx++),
                Status = "Active"
            });
        }

        if (toAdd.Count > 0)
        {
            db.Enrollments.AddRange(toAdd);
            db.SaveChanges();
        }
    }

    private static void SeedDemoAttendances(
        SimsDbContext db,
        int mainStudentId,
        List<User> activeStudents,
        List<ClassSession> sessions)
    {
        var existing = db.Attendances
            .Select(a => new { a.ClassSessionId, a.UserId })
            .ToHashSet();

        var statuses = new[] { "P", "P", "P", "L", "P", "A", "P", "P", "L", "P" };
        var toAdd = new List<Attendance>();

        // Thêm điểm danh cho an@sims.edu ở 10 buổi đầu
        for (var i = 0; i < Math.Min(10, sessions.Count); i++)
        {
            var s = sessions[i];
            if (existing.Contains(new { ClassSessionId = s.SessionId, UserId = mainStudentId }))
                continue;

            var st = statuses[i % statuses.Length];
            toAdd.Add(new Attendance
            {
                ClassSessionId = s.SessionId,
                UserId = mainStudentId,
                Status = st,
                AttendanceTime = st == "A" ? null : s.Date.Add((s.StartTime ?? new TimeOnly(8, 0)).ToTimeSpan()),
                Note = st == "L" ? "Đi muộn 10 phút" : (st == "A" ? "Nghỉ có phép" : null)
            });
            existing.Add(new { ClassSessionId = s.SessionId, UserId = mainStudentId });
        }

        // Thêm thêm điểm danh cho các sinh viên khác (tổng +15+ bản ghi)
        for (var i = 0; i < Math.Min(15, sessions.Count); i++)
        {
            var s = sessions[i];
            var student = activeStudents[(i + 3) % activeStudents.Count];
            if (existing.Contains(new { ClassSessionId = s.SessionId, UserId = student.UserId }))
                continue;

            var st = statuses[(i + 2) % statuses.Length];
            toAdd.Add(new Attendance
            {
                ClassSessionId = s.SessionId,
                UserId = student.UserId,
                Status = st,
                AttendanceTime = st == "A" ? null : s.Date.Add((s.StartTime ?? new TimeOnly(8, 0)).ToTimeSpan())
            });
            existing.Add(new { ClassSessionId = s.SessionId, UserId = student.UserId });
        }

        if (toAdd.Count > 0)
        {
            db.Attendances.AddRange(toAdd);
            db.SaveChanges();
        }
    }

    private static void SeedDemoSubmissions(
        SimsDbContext db,
        int mainStudentId,
        List<User> activeStudents,
        List<Assignment> assignments)
    {
        var existing = db.Submissions
            .Select(s => new { s.UserId, s.AssignmentId })
            .ToHashSet();

        var toAdd = new List<Submission>();
        var mainScores = new double?[] { 7.5, 8.0, 8.5, 9.0, 7.0, 9.5, null, null };

        // Bài nộp cho an@sims.edu để biểu đồ tiến độ điểm có nhiều mốc
        for (var i = 0; i < Math.Min(mainScores.Length, assignments.Count); i++)
        {
            var a = assignments[i];
            if (existing.Contains(new { UserId = mainStudentId, a.AssignmentId }))
                continue;

            var rawScore = mainScores[i];
            var scaledScore = rawScore.HasValue ? Math.Round(rawScore.Value * a.MaxScore / 10.0, 1) : (double?)null;
            var submittedAt = a.Deadline.AddDays(-1);
            toAdd.Add(new Submission
            {
                AssignmentId = a.AssignmentId,
                UserId = mainStudentId,
                Content = $"D-Bài nộp demo của An cho {a.Title}",
                SubmittedAt = submittedAt,
                Score = scaledScore,
                Feedback = scaledScore.HasValue ? "Trình bày rõ ràng, đúng trọng tâm." : null,
                GradedAt = scaledScore.HasValue ? submittedAt.AddHours(4) : null
            });
            existing.Add(new { UserId = mainStudentId, a.AssignmentId });
        }

        // Bài nộp thêm của các sinh viên khác (mix đã chấm & chưa chấm cho hàng đợi GV)
        for (var i = 0; i < Math.Min(12, assignments.Count); i++)
        {
            var a = assignments[i];
            var student = activeStudents[(i + 4) % activeStudents.Count];
            if (existing.Contains(new { student.UserId, a.AssignmentId }))
                continue;

            var graded = i % 3 != 0;
            var score = graded ? Math.Round((6.5 + (i % 4) * 0.8) * a.MaxScore / 10.0, 1) : (double?)null;
            var submittedAt = a.Deadline.AddHours(-12);
            toAdd.Add(new Submission
            {
                AssignmentId = a.AssignmentId,
                UserId = student.UserId,
                Content = $"D-Bài nộp demo cho {a.Title}",
                SubmittedAt = submittedAt,
                Score = score,
                Feedback = graded ? "Đạt yêu cầu." : null,
                GradedAt = graded ? submittedAt.AddHours(3) : null
            });
            existing.Add(new { student.UserId, a.AssignmentId });
        }

        if (toAdd.Count > 0)
        {
            db.Submissions.AddRange(toAdd);
            db.SaveChanges();
        }
    }

    private static void SeedAnnouncements(
        SimsDbContext db,
        User admin,
        User mainTeacher,
        List<Major> majors,
        List<ClassRoom> classes,
        List<User> activeStudents,
        int mainStudentId)
    {
        var teacherClasses = classes.Where(c => c.TeacherId == mainTeacher.UserId).ToList();
        if (teacherClasses.Count == 0)
            teacherClasses = classes;

        var existingIds = db.Announcements.Select(a => a.AnnouncementId).ToHashSet();
        var existingRecipients = db.AnnouncementRecipients
            .Select(r => new { r.AnnouncementId, r.StudentId })
            .ToHashSet();

        var baseTime = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.FromHours(7));
        var newAnnouncements = new List<Announcement>();
        var newRecipients = new List<AnnouncementRecipient>();

        for (var i = 1; i <= 15; i++)
        {
            var id = DeterministicGuid(1000 + i);
            var mode = i % 3; // 0: School, 1: Major, 2: Class
            var createdAt = baseTime.AddHours(i * 6);

            if (!existingIds.Contains(id))
            {
                if (mode == 0)
                {
                    newAnnouncements.Add(new Announcement
                    {
                        AnnouncementId = id,
                        SenderId = admin.UserId,
                        SenderName = admin.FullName,
                        Title = $"D-Thông báo toàn trường #{i}: Lịch thi và kế hoạch học kỳ",
                        Body = $"Nhà trường thông báo kế hoạch học tập và lịch kiểm tra đợt {i}. Sinh viên theo dõi lịch trên hệ thống SIMS.",
                        Audience = "School",
                        AudienceLabel = "Toàn trường",
                        ClassId = null,
                        MajorId = null,
                        CreatedAt = createdAt
                    });
                }
                else if (mode == 1)
                {
                    var major = majors[i % majors.Count];
                    newAnnouncements.Add(new Announcement
                    {
                        AnnouncementId = id,
                        SenderId = admin.UserId,
                        SenderName = admin.FullName,
                        Title = $"D-Thông báo ngành {major.Name} #{i}",
                        Body = $"Cập nhật đề cương môn học và hướng dẫn đăng ký đồ án cho sinh viên ngành {major.Name}.",
                        Audience = "Major",
                        AudienceLabel = $"Ngành {major.Name}",
                        ClassId = null,
                        MajorId = major.MajorId,
                        CreatedAt = createdAt
                    });
                }
                else
                {
                    var cls = teacherClasses[i % teacherClasses.Count];
                    newAnnouncements.Add(new Announcement
                    {
                        AnnouncementId = id,
                        SenderId = mainTeacher.UserId,
                        SenderName = mainTeacher.FullName,
                        Title = $"D-Nhắc nhở lớp {cls.Code} #{i}: Chuẩn bị tài liệu buổi tới",
                        Body = $"Các bạn lớp {cls.Name} xem trước slide chương mới và hoàn thành bài tập đúng hạn.",
                        Audience = "Class",
                        AudienceLabel = $"Lớp {cls.Code} - {cls.Name}",
                        ClassId = cls.ClassId,
                        MajorId = null,
                        CreatedAt = createdAt
                    });
                }
            }

            // Gửi đến an@sims.edu + 1 sinh viên khác để bảng announcement_recipients có >= 15 dòng
            var recipientIds = new[] { mainStudentId, activeStudents[i % activeStudents.Count].UserId }.Distinct();
            foreach (var studentId in recipientIds)
            {
                if (existingRecipients.Contains(new { AnnouncementId = id, StudentId = studentId }))
                    continue;

                newRecipients.Add(new AnnouncementRecipient
                {
                    AnnouncementId = id,
                    StudentId = studentId,
                    ReadAt = i <= 7 ? createdAt.AddHours(2) : null
                });
                existingRecipients.Add(new { AnnouncementId = id, StudentId = studentId });
            }
        }

        if (newAnnouncements.Count > 0)
        {
            db.Announcements.AddRange(newAnnouncements);
            db.SaveChanges();
        }

        if (newRecipients.Count > 0)
        {
            db.AnnouncementRecipients.AddRange(newRecipients);
            db.SaveChanges();
        }
    }

    private static void SeedAssignmentNotifications(
        SimsDbContext db,
        List<Assignment> assignments,
        List<User> activeStudents,
        int mainStudentId)
    {
        var existingEventAssignments = db.AssignmentNotificationEvents
            .ToDictionary(e => e.AssignmentId, e => e);
        var existingEventRecipients = db.AssignmentNotificationRecipients
            .Select(r => new { r.EventId, r.StudentId })
            .ToHashSet();
        var existingReminders = db.AssignmentDeadlineReminders
            .Select(r => r.ReminderId)
            .ToHashSet();
        var existingStudentNotifs = db.StudentNotifications
            .Select(n => new { n.EventId, n.Kind, n.StudentId })
            .ToHashSet();

        var newEvents = new List<AssignmentNotificationEvent>();
        var newRecipients = new List<AssignmentNotificationRecipient>();
        var newReminders = new List<AssignmentDeadlineReminder>();
        var newStudentNotifs = new List<StudentNotification>();

        var targetAssignments = assignments.Take(15).ToList();
        for (var i = 0; i < targetAssignments.Count; i++)
        {
            var a = targetAssignments[i];
            var dueAt = new DateTimeOffset(DateTime.SpecifyKind(a.Deadline, DateTimeKind.Unspecified), TimeSpan.FromHours(7));
            var createdAt = dueAt.AddDays(-7);

            AssignmentNotificationEvent ev;
            if (existingEventAssignments.TryGetValue(a.AssignmentId, out var found))
            {
                ev = found;
            }
            else
            {
                ev = new AssignmentNotificationEvent
                {
                    EventId = DeterministicGuid(2000 + i + 1),
                    AssignmentId = a.AssignmentId,
                    ClassRoomId = a.ClassId,
                    Title = $"Bài tập mới: {a.Title}",
                    CreatedAt = createdAt,
                    DueAt = dueAt,
                    PublishedAt = createdAt.AddMinutes(1)
                };
                newEvents.Add(ev);
                existingEventAssignments[a.AssignmentId] = ev;
            }

            var reminderId = DeterministicGuid(3000 + i + 1);
            if (!existingReminders.Contains(reminderId))
            {
                newReminders.Add(new AssignmentDeadlineReminder
                {
                    ReminderId = reminderId,
                    SourceEventId = ev.EventId,
                    AssignmentId = a.AssignmentId,
                    ClassRoomId = a.ClassId,
                    Kind = AssignmentNotificationKind.DeadlineReminder24Hours,
                    DueAt = dueAt,
                    NotifyAt = dueAt.AddHours(-24),
                    Status = i < 5 ? "Sent" : "Pending",
                    CompletedAt = i < 5 ? dueAt.AddHours(-24) : null
                });
            }

            var studentIds = new[] { mainStudentId, activeStudents[i % activeStudents.Count].UserId }.Distinct();
            foreach (var studentId in studentIds)
            {
                if (!existingEventRecipients.Contains(new { ev.EventId, StudentId = studentId }))
                {
                    newRecipients.Add(new AssignmentNotificationRecipient
                    {
                        EventId = ev.EventId,
                        StudentId = studentId
                    });
                    existingEventRecipients.Add(new { ev.EventId, StudentId = studentId });
                }

                if (!existingStudentNotifs.Contains(new { ev.EventId, Kind = AssignmentNotificationKind.AssignmentCreated, StudentId = studentId }))
                {
                    newStudentNotifs.Add(new StudentNotification
                    {
                        EventId = ev.EventId,
                        AssignmentId = a.AssignmentId,
                        ClassRoomId = a.ClassId,
                        StudentId = studentId,
                        Kind = AssignmentNotificationKind.AssignmentCreated,
                        Title = ev.Title,
                        DueAt = dueAt,
                        CreatedAt = createdAt,
                        ReadAt = i < 6 ? createdAt.AddHours(3) : null
                    });
                    existingStudentNotifs.Add(new { ev.EventId, Kind = AssignmentNotificationKind.AssignmentCreated, StudentId = studentId });
                }
            }
        }

        if (newEvents.Count > 0)
        {
            db.AssignmentNotificationEvents.AddRange(newEvents);
            db.SaveChanges();
        }

        if (newRecipients.Count > 0)
        {
            db.AssignmentNotificationRecipients.AddRange(newRecipients);
            db.SaveChanges();
        }

        if (newReminders.Count > 0)
        {
            db.AssignmentDeadlineReminders.AddRange(newReminders);
            db.SaveChanges();
        }

        if (newStudentNotifs.Count > 0)
        {
            db.StudentNotifications.AddRange(newStudentNotifs);
            db.SaveChanges();
        }
    }

    private static Guid DeterministicGuid(int seed) =>
        Guid.Parse($"0000{seed:X4}-D000-4000-8000-000000000001");
}

