using SIMS.SimsDB.Entities;

namespace SIMS.SimsDB.Seed.Members;

// Dữ liệu demo của HIẾU: ngành + môn có chuỗi tiên quyết (phục vụ thử Môn học và quy tắc ghi danh).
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
