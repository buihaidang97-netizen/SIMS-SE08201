using SIMS.SimsDB.Entities;

namespace SIMS.SimsDB.Seed;

public static class DbSeeder
{
    // Seed 15 ban cho moi bang. Chi chay khi DB con rong (idempotent).
    // Luu theo tung giai doan vi khoa ngoai can Id da duoc sinh o buoc truoc.
    public static void Seed(SimsDbContext db)
    {
        db.Database.EnsureCreated();
        if (db.Users.Any()) return;

        var password = BCrypt.Net.BCrypt.HashPassword("123456");

        var majorNames = new[]
        {
            "Cong nghe thong tin", "Khoa hoc may tinh", "An toan thong tin", "Ky thuat phan mem",
            "He thong thong tin", "Mang may tinh", "Tri tue nhan tao", "Khoa hoc du lieu",
            "Thuong mai dien tu", "Quan tri kinh doanh", "Ke toan", "Tai chinh ngan hang",
            "Marketing", "Ngon ngu Anh", "Thiet ke do hoa"
        };
        var majors = Enumerable.Range(0, 15)
            .Select(i => new Major { Code = $"M{i + 1:D2}", Name = majorNames[i] })
            .ToList();
        db.Majors.AddRange(majors);
        db.SaveChanges();

        var subjects = Enumerable.Range(0, 15)
            .Select(i => new Subject
            {
                Code = $"SUB{i + 1:D2}",
                Name = $"Mon hoc {i + 1}",
                Credits = 2 + (i % 3),
                MajorId = majors[i % majors.Count].MajorId
            })
            .ToList();
        db.Subjects.AddRange(subjects);
        db.SaveChanges();
        for (int i = 5; i < subjects.Count; i++)
            subjects[i].PrerequisiteId = subjects[i - 5].SubjectId;
        db.SaveChanges();

        var studentNames = new[]
        {
            "Le Van An", "Pham Thi Binh", "Nguyen Van Cuong", "Tran Thi Dung", "Le Minh Duc",
            "Pham Van Giang", "Vo Thi Ha", "Dang Van Hung", "Bui Thi Lan", "Do Van Minh",
            "Ngo Thi Nga", "Ly Van Phong"
        };
        var studentEmails = new[]
        {
            "an@sims.edu", "binh@sims.edu", "cuong@sims.edu", "dung@sims.edu", "duc@sims.edu",
            "giang@sims.edu", "ha@sims.edu", "hung@sims.edu", "lan@sims.edu", "minh@sims.edu",
            "nga@sims.edu", "phong@sims.edu"
        };
        var users = new List<User>
        {
            new User { Email = "admin@sims.edu", FullName = "Nguyen Van Admin", Role = Roles.Admin, HashPassword = password },
            new User { Email = "teacher@sims.edu", FullName = "Tran Thi Teacher", Role = Roles.Teacher, HashPassword = password },
            new User { Email = "teacher2@sims.edu", FullName = "Hoang Van Giao", Role = Roles.Teacher, HashPassword = password }
        };
        for (int i = 0; i < studentNames.Length; i++)
            users.Add(new User
            {
                Email = studentEmails[i],
                FullName = studentNames[i],
                Role = Roles.Student,
                StudentCode = $"BH{i + 1:D5}",
                MajorId = majors[i % majors.Count].MajorId
            });
        foreach (var u in users)
            u.HashPassword = password;
        db.Users.AddRange(users);
        db.SaveChanges();

        var teachers = users.Where(u => u.Role == Roles.Teacher).ToList();
        var students = users.Where(u => u.Role == Roles.Student).ToList();
        // Sample dates stay within December 2026: enrollment -> session -> deadline -> submission.
        var baseDate = new DateTime(2026, 12, 2);

        var classes = Enumerable.Range(0, 15)
            .Select(i => new ClassRoom
            {
                Code = $"CLS{i + 1:D2}",
                SubjectId = subjects[i].SubjectId,
                TeacherId = teachers[i % teachers.Count].UserId,
                Capacity = 30 + (i % 3) * 5,
                Semester = i % 2 == 0 ? "2026.1" : "2026.2"
            })
            .ToList();
        db.ClassRooms.AddRange(classes);
        db.SaveChanges();

        var sessions = Enumerable.Range(0, 15)
            .Select(i => new ClassSession
            {
                ClassId = classes[i].ClassId,
                Date = baseDate.AddDays(i),
                Topic = $"Buoi hoc {i + 1}"
            })
            .ToList();
        db.ClassSessions.AddRange(sessions);
        db.SaveChanges();

        var enrollments = Enumerable.Range(0, 15)
            .Select(i => new Enrollment
            {
                UserId = students[i % students.Count].UserId,
                ClassId = classes[i].ClassId,
                EnrolledAt = baseDate.AddDays(i - 1),
                Status = "Active"
            })
            .ToList();
        db.Enrollments.AddRange(enrollments);
        db.SaveChanges();

        var assignments = Enumerable.Range(0, 15)
            .Select(i => new Assignment
            {
                ClassId = classes[i].ClassId,
                Title = $"Bai tap {i + 1}",
                Type = i % 2 == 0 ? "Essay" : "Quiz",
                MaxScore = i % 2 == 0 ? 10 : 100,
                Deadline = baseDate.AddDays(14 + i)
            })
            .ToList();
        db.Assignments.AddRange(assignments);
        db.SaveChanges();

        var submissions = Enumerable.Range(0, 15)
            .Select(i => new Submission
            {
                AssignmentId = assignments[i].AssignmentId,
                UserId = students[i % students.Count].UserId,
                Content = $"Bai nop cua sinh vien {i + 1}",
                SubmittedAt = baseDate.AddDays(15 + i),
                Score = i % 3 == 0 ? null : (i % 2 == 0 ? 8 : 75)
            })
            .ToList();
        db.Submissions.AddRange(submissions);
        db.SaveChanges();

        var statuses = new[] { "P", "A", "L" };
        var attendances = Enumerable.Range(0, 15)
            .Select(i => new Attendance
            {
                ClassSessionId = sessions[i].SessionId,
                UserId = students[i % students.Count].UserId,
                Status = statuses[i % 3]
            })
            .ToList();
        db.Attendances.AddRange(attendances);
        db.SaveChanges();
    }
}
