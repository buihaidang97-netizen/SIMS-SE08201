using SIMS.Models;
using SIMS.Patterns.EnrollmentRules;
using SIMS.SimsDB.Entities;

namespace SIMS.Tests.Unit.Enrollments;

public sealed class EnrollmentRulesTests
{
    private static EnrollmentContext Context(int capacity = 30, int activeCount = 0, params int[] enrolled) =>
        new(new EnrollmentClassInfo(7, "SE1801", MajorId: 1, capacity, null, null, 0), activeCount, enrolled);

    private static EnrollmentStudentInfo Student(int id = 100, string role = Roles.Student, string status = UserStatuses.Active, int? majorId = 1) =>
        new(id, "ST" + id, "Sinh viên " + id, role, status, majorId);

    [Fact]
    public void ActiveStudent_ActiveStudent_Passes() =>
        Assert.Null(new ActiveStudentRule().Check(Context(), Student()));

    [Theory]
    [InlineData(UserStatuses.Inactive)]
    [InlineData(UserStatuses.Rejected)]
    public void ActiveStudent_NotActive_ReturnsStudentInactive(string status) =>
        Assert.Equal(EnrollmentResult.StudentInactive, new ActiveStudentRule().Check(Context(), Student(status: status)));

    [Fact]
    public void ActiveStudent_TeacherAccount_ReturnsStudentNotFound() =>
        Assert.Equal(EnrollmentResult.StudentNotFound, new ActiveStudentRule().Check(Context(), Student(role: Roles.Teacher)));

    [Fact]
    public void MajorMatch_SameMajor_Passes() =>
        Assert.Null(new MajorMatchRule().Check(Context(), Student(majorId: 1)));

    [Theory]
    [InlineData(2)]
    [InlineData(null)]
    public void MajorMatch_OtherOrNoMajor_ReturnsMajorMismatch(int? majorId) =>
        Assert.Equal(EnrollmentResult.MajorMismatch, new MajorMatchRule().Check(Context(), Student(majorId: majorId)));

    [Fact]
    public void NotEnrolled_NewStudent_Passes() =>
        Assert.Null(new NotEnrolledRule().Check(Context(enrolled: [200]), Student(100)));

    [Fact]
    public void NotEnrolled_AlreadyInClass_ReturnsAlreadyEnrolled() =>
        Assert.Equal(EnrollmentResult.AlreadyEnrolled, new NotEnrolledRule().Check(Context(enrolled: [100]), Student(100)));

    [Fact]
    public void NotEnrolled_AcceptedEarlierInSameBatch_ReturnsAlreadyEnrolled()
    {
        var context = Context();
        context.Accept(100);

        Assert.Equal(EnrollmentResult.AlreadyEnrolled, new NotEnrolledRule().Check(context, Student(100)));
    }

    [Fact]
    public void Capacity_LastSeatLeft_Passes() =>
        Assert.Null(new CapacityRule().Check(Context(capacity: 30, activeCount: 29), Student()));

    [Fact]
    public void Capacity_Full_ReturnsClassFull() =>
        Assert.Equal(EnrollmentResult.ClassFull, new CapacityRule().Check(Context(capacity: 30, activeCount: 30), Student()));

    [Fact]
    public void Capacity_FilledBySameBatch_ReturnsClassFull()
    {
        var context = Context(capacity: 2, activeCount: 1);
        context.Accept(100);

        Assert.Equal(EnrollmentResult.ClassFull, new CapacityRule().Check(context, Student(101)));
    }
}
