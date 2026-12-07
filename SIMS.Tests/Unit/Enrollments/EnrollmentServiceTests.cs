using Microsoft.Extensions.Logging.Abstractions;
using SIMS.Models;
using SIMS.Patterns.EnrollmentRules;
using SIMS.Services;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Unit.Classes;

namespace SIMS.Tests.Unit.Enrollments;

public sealed class EnrollmentServiceTests
{
    // "Hôm nay" cố định: 07/12/2026.
    private static readonly DateTime Today = new(2026, 12, 7);
    private const int ClassId = 7;

    private readonly FakeEnrollmentRepository _repo = new();
    private readonly EnrollmentService _service;

    public EnrollmentServiceTests()
    {
        IEnrollmentRule[] rules = [new ActiveStudentRule(), new MajorMatchRule(), new NotEnrolledRule(), new CapacityRule()];
        _service = new EnrollmentService(_repo, rules, new FixedTimeProvider(new DateTimeOffset(Today.AddHours(9), TimeSpan.Zero)),
            NullLogger<EnrollmentService>.Instance);
        SetClass();
    }

    // Lớp ngành 1, mặc định đang học (bắt đầu trước hôm nay, kết thúc sau hôm nay).
    private void SetClass(int capacity = 30, DateTime? start = null, DateTime? end = null) =>
        _repo.Classes[ClassId] = new EnrollmentClassInfo(ClassId, "SE1801", 1, capacity, start ?? Today.AddDays(-7), end ?? Today.AddDays(60), 0);

    private void AddStudent(int id, string status = UserStatuses.Active, int? majorId = 1, string role = Roles.Student) =>
        _repo.Students[id] = new EnrollmentStudentInfo(id, "ST" + id, "Sinh viên " + id, role, status, majorId);

    private void AddEnrollment(int userId, string status = "Active") =>
        _repo.Enrollments.Add(new Enrollment { UserId = userId, ClassId = ClassId, Status = status });

    private static EnrollmentResult ResultOf(EnrollBatchResult batch, int userId) => batch.Outcomes.Single(o => o.UserId == userId).Result;

    // ---------- EnrollAsync ----------

    [Fact]
    public async Task Enroll_ValidStudents_SavesAllInOneTransaction()
    {
        AddStudent(100);
        AddStudent(101);

        var batch = await _service.EnrollAsync(ClassId, [100, 101]);

        Assert.Equal(EnrollmentResult.Success, batch.Result);
        Assert.Equal(2, batch.AcceptedCount);
        Assert.Equal((1, 1), (_repo.TransactionCalls, _repo.AddCalls));
        Assert.All(_repo.Enrollments, e => Assert.Equal((ClassId, "Active", Today.AddHours(9)), (e.ClassId, e.Status, e.EnrolledAt)));
    }

    [Theory]
    [InlineData(UserStatuses.Inactive, 1, EnrollmentResult.StudentInactive)]
    [InlineData(UserStatuses.Active, 2, EnrollmentResult.MajorMismatch)]
    public async Task Enroll_InvalidStudent_RejectedWithReasonAndNothingSaved(string status, int majorId, EnrollmentResult expected)
    {
        AddStudent(100, status, majorId);

        var batch = await _service.EnrollAsync(ClassId, [100]);

        Assert.Equal(expected, ResultOf(batch, 100));
        Assert.Equal(0, _repo.AddCalls);
    }

    [Fact]
    public async Task Enroll_AlreadyInClass_ReturnsAlreadyEnrolled()
    {
        AddStudent(100);
        AddEnrollment(100);

        var batch = await _service.EnrollAsync(ClassId, [100]);

        Assert.Equal(EnrollmentResult.AlreadyEnrolled, ResultOf(batch, 100));
        Assert.Equal(0, _repo.AddCalls);
    }

    [Fact]
    public async Task Enroll_UnknownUser_ReturnsStudentNotFound()
    {
        var batch = await _service.EnrollAsync(ClassId, [999]);

        Assert.Equal(EnrollmentResult.StudentNotFound, ResultOf(batch, 999));
    }

    [Fact]
    public async Task Enroll_BatchExceedsCapacity_AcceptsUntilFullThenClassFull()
    {
        SetClass(capacity: 3);
        AddEnrollment(1);
        AddStudent(100);
        AddStudent(101);
        AddStudent(102);

        var batch = await _service.EnrollAsync(ClassId, [100, 101, 102]);

        Assert.Equal([EnrollmentResult.Success, EnrollmentResult.Success, EnrollmentResult.ClassFull], batch.Outcomes.Select(o => o.Result));
        Assert.Equal(3, _repo.Enrollments.Count);
    }

    [Fact]
    public async Task Enroll_MixedBatch_SavesOnlyValidStudentsAndDuplicatesIdsOnce()
    {
        AddStudent(100);
        AddStudent(101, majorId: 2);

        var batch = await _service.EnrollAsync(ClassId, [100, 101, 100]);

        Assert.Equal(2, batch.Outcomes.Count);
        Assert.Equal(1, batch.AcceptedCount);
        Assert.Equal(EnrollmentResult.MajorMismatch, Assert.Single(batch.Rejected).Result);
        Assert.Equal(100, Assert.Single(_repo.Enrollments).UserId);
    }

    [Fact]
    public async Task Enroll_ClassClosed_RejectsWholeBatch()
    {
        SetClass(start: Today.AddDays(-90), end: Today.AddDays(-1));
        AddStudent(100);

        var batch = await _service.EnrollAsync(ClassId, [100]);

        Assert.Equal(EnrollmentResult.ClassClosed, batch.Result);
        Assert.Empty(batch.Outcomes);
        Assert.Equal(0, _repo.AddCalls);
    }

    [Fact]
    public async Task Enroll_ClassNotStartedYet_IsAllowed()
    {
        SetClass(start: Today.AddDays(7), end: Today.AddDays(90));
        AddStudent(100);

        var batch = await _service.EnrollAsync(ClassId, [100]);

        Assert.Equal(1, batch.AcceptedCount);
    }

    [Fact]
    public async Task Enroll_ClassNotFound_ReturnsClassNotFound()
    {
        var batch = await _service.EnrollAsync(404, [100]);

        Assert.Equal(EnrollmentResult.ClassNotFound, batch.Result);
    }

    [Fact]
    public async Task Enroll_UniqueConflictFromConcurrentSave_ReturnsConcurrencyConflict()
    {
        AddStudent(100);
        _repo.FailNextAdd = true;

        var batch = await _service.EnrollAsync(ClassId, [100]);

        Assert.Equal(EnrollmentResult.ConcurrencyConflict, batch.Result);
        Assert.Empty(_repo.Enrollments);
    }

    [Fact]
    public async Task Enroll_NoIds_DoesNothing()
    {
        var batch = await _service.EnrollAsync(ClassId, []);

        Assert.Empty(batch.Outcomes);
        Assert.Equal((0, 0), (_repo.TransactionCalls, _repo.AddCalls));
    }

    // ---------- RemoveAsync ----------

    [Fact]
    public async Task Remove_EnrolledWithoutLearningData_DeletesEnrollment()
    {
        AddEnrollment(100);

        Assert.Equal(EnrollmentResult.Success, await _service.RemoveAsync(ClassId, 100));
        Assert.Empty(_repo.Enrollments);
    }

    [Fact]
    public async Task Remove_HasAttendanceOrSubmission_IsBlocked()
    {
        AddEnrollment(100);
        _repo.LearningData.Add((ClassId, 100));

        Assert.Equal(EnrollmentResult.HasLearningData, await _service.RemoveAsync(ClassId, 100));
        Assert.Equal(0, _repo.RemoveCalls);
    }

    [Fact]
    public async Task Remove_NotInClass_ReturnsNotEnrolled()
    {
        Assert.Equal(EnrollmentResult.NotEnrolled, await _service.RemoveAsync(ClassId, 100));
    }

    [Fact]
    public async Task Remove_ClassClosed_IsBlocked()
    {
        SetClass(start: Today.AddDays(-90), end: Today.AddDays(-1));
        AddEnrollment(100);

        Assert.Equal(EnrollmentResult.ClassClosed, await _service.RemoveAsync(ClassId, 100));
        Assert.Equal(0, _repo.RemoveCalls);
    }

    // ---------- GetPanelAsync ----------

    [Fact]
    public async Task GetPanel_NoMajorFilter_DefaultsToClassMajorAndTrimsSearch()
    {
        var panel = await _service.GetPanelAsync(ClassId, "  an  ", null);

        Assert.Equal((1, "an", true), (panel!.MajorFilter, panel.Search, panel.CanEnroll));
        Assert.Equal((ClassId, "an", (int?)1, EnrollmentService.PanelLimit), _repo.LastSearch);
    }

    [Fact]
    public async Task GetPanel_AllMajors_SearchesWithoutMajor()
    {
        var panel = await _service.GetPanelAsync(ClassId, null, 0);

        Assert.Equal(0, panel!.MajorFilter);
        Assert.Null(_repo.LastSearch!.Value.MajorId);
    }

    [Fact]
    public async Task GetPanel_ClosedClass_CannotEnroll()
    {
        SetClass(start: Today.AddDays(-90), end: Today.AddDays(-1));

        Assert.False((await _service.GetPanelAsync(ClassId, null, null))!.CanEnroll);
    }

    [Fact]
    public async Task GetPanel_ClassNotFound_ReturnsNull()
    {
        Assert.Null(await _service.GetPanelAsync(404, null, null));
    }
}
