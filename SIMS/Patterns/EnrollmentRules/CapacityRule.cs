using SIMS.Models;

namespace SIMS.Patterns.EnrollmentRules;

/// <summary>Quy tắc 4: lớp còn chỗ (sĩ số hiện tại, tính cả SV vừa nhận ở cùng lô, nhỏ hơn sức chứa).</summary>
public sealed class CapacityRule : IEnrollmentRule
{
    public EnrollmentResult? Check(EnrollmentContext context, EnrollmentStudentInfo student) =>
        context.ActiveCount < context.Class.Capacity ? null : EnrollmentResult.ClassFull;
}
