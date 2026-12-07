using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Patterns.EnrollmentRules;

/// <summary>Quy tắc 1: tài khoản phải là sinh viên và đang hoạt động.</summary>
public sealed class ActiveStudentRule : IEnrollmentRule
{
    public EnrollmentResult? Check(EnrollmentContext context, EnrollmentStudentInfo student)
    {
        if (student.Role != Roles.Student)
            return EnrollmentResult.StudentNotFound;
        return student.Status == UserStatuses.Active ? null : EnrollmentResult.StudentInactive;
    }
}
