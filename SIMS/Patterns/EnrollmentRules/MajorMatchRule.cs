using SIMS.Models;

namespace SIMS.Patterns.EnrollmentRules;

/// <summary>Quy tắc 2: ngành của sinh viên phải trùng ngành của lớp.</summary>
public sealed class MajorMatchRule : IEnrollmentRule
{
    public EnrollmentResult? Check(EnrollmentContext context, EnrollmentStudentInfo student) =>
        student.MajorId == context.Class.MajorId ? null : EnrollmentResult.MajorMismatch;
}
