using SIMS.Models;

namespace SIMS.Patterns.EnrollmentRules;

/// <summary>Quy tắc 3: sinh viên chưa có trong lớp (kể cả vừa được nhận ở cùng lô).</summary>
public sealed class NotEnrolledRule : IEnrollmentRule
{
    public EnrollmentResult? Check(EnrollmentContext context, EnrollmentStudentInfo student) =>
        context.EnrolledUserIds.Contains(student.UserId) ? EnrollmentResult.AlreadyEnrolled : null;
}
