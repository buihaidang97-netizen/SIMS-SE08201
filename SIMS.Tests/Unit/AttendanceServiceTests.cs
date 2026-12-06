using SIMS.Models;
using SIMS.Services;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Fakes;
using Xunit;

namespace SIMS.Tests.Unit;

public class AttendanceServiceTests
{
    private readonly FakeAttendanceRepository _repository = new();

    private AttendanceService Service => new(_repository);

    [Fact]
    public async Task GetClasses_ReturnsOnlyCurrentTeachersClasses()
    {
        var result = await Service.GetClassesAsync(5);

        Assert.True(result.Succeeded);
        Assert.Equal(new[] { 10, 12 }, result.Data!.Select(item => item.ClassRoomId));
    }

    [Fact]
    public async Task GetSessions_FiltersOtherClassesAndOrdersByDate()
    {
        var result = await Service.GetSessionsAsync(5, 10);

        Assert.True(result.Succeeded);
        Assert.Equal(new[] { 102, 101 }, result.Data!.Select(item => item.ClassSessionId));
    }

    [Fact]
    public async Task Read_EmptyLists_AreSuccessful()
    {
        var sessions = await Service.GetSessionsAsync(5, 12);
        Assert.True(sessions.Succeeded);
        Assert.Empty(sessions.Data!);
        _repository.RolesByUser[7] = Roles.Teacher;
        var classes = await Service.GetClassesAsync(7);
        Assert.True(classes.Succeeded);
        Assert.Empty(classes.Data!);
        _repository.Enrollments.Clear();
        var sheet = await Service.GetSheetAsync(5, 10, 101);
        Assert.True(sheet.Succeeded);
        Assert.Empty(sheet.Data!.Students);
    }

    [Fact]
    public async Task GetSheet_FiltersIneligibleAndWrongRoleAndDeduplicatesEnrollment()
    {
        _repository.Enrollments.Add(new(10, 24, "BH24", "D", Roles.Student, false));
        _repository.Enrollments.Add(new(10, 25, "BH25", "E", Roles.Teacher, true));
        _repository.Enrollments.Add(new(11, 26, "BH26", "F", Roles.Student, true));
        _repository.Enrollments.Add(_repository.Enrollments[0]);

        var result = await Service.GetSheetAsync(5, 10, 101);

        Assert.True(result.Succeeded);
        Assert.Equal(new[] { 21, 22, 23 }, result.Data!.Students.Select(item => item.StudentId));
        Assert.All(result.Data.Students, student => Assert.Null(student.Status));
        Assert.Null(result.Data.Students.Single(student => student.StudentId == 23).StudentCode);
    }

    [Fact]
    public async Task GetSheet_PreservesExistingPAL()
    {
        _repository.SavedMarks[(101, 21)] = "P";
        _repository.SavedMarks[(101, 22)] = "A";
        _repository.SavedMarks[(101, 23)] = "L";

        var result = await Service.GetSheetAsync(5, 10, 101);

        Assert.Equal(new[] { "P", "A", "L" }, result.Data!.Students.Select(student => student.Status));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(21)]
    [InlineData(99)]
    public async Task ReadAndSave_NotTeacher_DoesNotExposeRosterOrWrite(int userId)
    {
        var read = await Service.GetSheetAsync(userId, 10, 101);
        var save = await Service.SaveAsync(userId, Request());

        Assert.Equal(AttendanceResultCode.Forbidden, read.Code);
        Assert.Null(read.Data);
        Assert.Equal(AttendanceResultCode.Forbidden, save.Code);
        Assert.Equal(0, _repository.RosterReads);
        Assert.Equal(0, _repository.Writes);
    }

    [Fact]
    public async Task ReadAndSave_AdminCannotBypassTeacherRole()
    {
        _repository.RolesByUser[5] = Roles.Admin;
        Assert.Equal(AttendanceResultCode.Forbidden, (await Service.GetClassesAsync(5)).Code);
        Assert.Equal(AttendanceResultCode.Forbidden, (await Service.GetSessionsAsync(5, 10)).Code);
        Assert.Equal(AttendanceResultCode.Forbidden, (await Service.SaveAsync(5, Request())).Code);
        Assert.Equal(0, _repository.RosterReads);
    }

    [Fact]
    public async Task ReadAndSave_OtherTeacher_DoesNotExposeRosterOrWrite()
    {
        var read = await Service.GetSheetAsync(6, 10, 101);
        var save = await Service.SaveAsync(6, Request());

        Assert.Equal(AttendanceResultCode.Forbidden, read.Code);
        Assert.Null(read.Data);
        Assert.Equal(AttendanceResultCode.Forbidden, save.Code);
        Assert.Equal(0, _repository.RosterReads);
        Assert.Equal(0, _repository.Writes);
    }

    [Theory]
    [InlineData(999, 101, AttendanceResultCode.NotFound)]
    [InlineData(10, 999, AttendanceResultCode.NotFound)]
    [InlineData(10, 201, AttendanceResultCode.InvalidRequest)]
    [InlineData(0, 101, AttendanceResultCode.InvalidRequest)]
    [InlineData(10, 0, AttendanceResultCode.InvalidRequest)]
    public async Task ReadAndSave_InvalidClassOrSession_RejectsBeforeRosterRead(int classId, int sessionId, AttendanceResultCode expected)
    {
        Assert.Equal(expected, (await Service.GetSheetAsync(5, classId, sessionId)).Code);
        Assert.Equal(expected, (await Service.SaveAsync(5, Request() with { ClassRoomId = classId, ClassSessionId = sessionId })).Code);
        Assert.Equal(0, _repository.RosterReads);
        Assert.Equal(0, _repository.Writes);
    }

    [Fact]
    public async Task Save_ValidPAL_CanReadBackAndUpdateWithoutDuplicates()
    {
        var first = await Service.SaveAsync(5, Request());
        var second = await Service.SaveAsync(5, Request("A", "P", "L"));
        var third = await Service.SaveAsync(5, Request("A", "P", "L"));
        var sheet = await Service.GetSheetAsync(5, 10, 101);

        Assert.True(first.Succeeded && second.Succeeded && third.Succeeded);
        Assert.Equal(3, first.Data);
        Assert.Equal(3, _repository.SavedMarks.Count);
        Assert.Equal(new[] { "A", "P", "L" }, sheet.Data!.Students.Select(student => student.Status));
        Assert.Equal(3, _repository.Commits);
        Assert.Equal(0, _repository.Rollbacks);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("p")]
    [InlineData("X")]
    [InlineData("PAL")]
    [InlineData("P\n")]
    public async Task Save_InvalidStatus_ReturnsRowErrorAndWritesNothing(string? status)
    {
        var result = await Service.SaveAsync(5, Request("P", status, "L"));

        Assert.Equal(AttendanceResultCode.InvalidRequest, result.Code);
        Assert.Contains(result.Errors, error => error.RowIndex == 1 && error.Field == "Status");
        Assert.Equal(0, _repository.Writes);
        Assert.Empty(_repository.SavedMarks);
        Assert.Equal(1, _repository.Rollbacks);
    }

    [Fact]
    public async Task Save_DuplicateStudent_RejectsAllRows()
    {
        var request = new SaveAttendanceRequest(10, 101, new[] { new SaveAttendanceStudentRequest(21, "P"), new(21, "A"), new(23, "L") });
        var result = await Service.SaveAsync(5, request);

        Assert.Equal(AttendanceResultCode.InvalidRequest, result.Code);
        Assert.Contains(result.Errors, error => error.RowIndex == 1 && error.Field == "StudentId");
        Assert.Equal(0, _repository.Writes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Save_InvalidStudentId_RejectsAllRows(int studentId)
    {
        var rows = Request().Students!.ToArray();
        rows[1] = new(studentId, "A");
        var result = await Service.SaveAsync(5, new(10, 101, rows));

        Assert.Equal(AttendanceResultCode.InvalidRequest, result.Code);
        Assert.Equal(0, _repository.Writes);
    }

    [Fact]
    public async Task Save_NullOrEmptyInput_RejectsWithoutWrite()
    {
        Assert.Equal(AttendanceResultCode.InvalidRequest, (await Service.SaveAsync(5, null)).Code);
        Assert.Equal(AttendanceResultCode.InvalidRequest, (await Service.SaveAsync(5, new(10, 101, null))).Code);
        Assert.Equal(AttendanceResultCode.InvalidRequest, (await Service.SaveAsync(5, new(10, 101, Array.Empty<SaveAttendanceStudentRequest>()))).Code);
        Assert.Equal(AttendanceResultCode.InvalidRequest, (await Service.SaveAsync(5, new(10, 101, new SaveAttendanceStudentRequest[] { null! }))).Code);
        Assert.Equal(0, _repository.Writes);
    }

    [Fact]
    public async Task Save_MissingStudent_ReturnsRosterChanged()
    {
        var result = await Service.SaveAsync(5, new(10, 101, Request().Students!.Take(2).ToArray()));

        Assert.Equal(AttendanceResultCode.RosterChanged, result.Code);
        Assert.Equal(0, _repository.Writes);
    }

    [Fact]
    public async Task Save_ExtraStudent_ReturnsRosterChanged()
    {
        var rows = Request().Students!.Append(new SaveAttendanceStudentRequest(999, "P")).ToArray();

        Assert.Equal(AttendanceResultCode.RosterChanged, (await Service.SaveAsync(5, new(10, 101, rows))).Code);
        Assert.Equal(0, _repository.Writes);
    }

    [Fact]
    public async Task Save_ReorderedRows_AssociatesStatusesWithStudentIds()
    {
        var request = new SaveAttendanceRequest(10, 101, new[] { new SaveAttendanceStudentRequest(23, "P"), new(21, "L"), new(22, "A") });

        Assert.True((await Service.SaveAsync(5, request)).Succeeded);
        Assert.Equal("P", _repository.SavedMarks[(101, 23)]);
        Assert.Equal("L", _repository.SavedMarks[(101, 21)]);
        Assert.Equal("A", _repository.SavedMarks[(101, 22)]);
    }

    [Fact]
    public async Task Save_UnauthorizedMalformedRows_ReturnsNoRowDetails()
    {
        var result = await Service.SaveAsync(6, Request("INVALID"));

        Assert.Equal(AttendanceResultCode.Forbidden, result.Code);
        Assert.All(result.Errors, error => Assert.Null(error.RowIndex));
        Assert.Equal(0, _repository.RosterReads);
    }

    [Theory]
    [InlineData(24)]
    [InlineData(999)]
    public async Task Save_OutsideOrUnknownStudent_ReturnsRosterChanged(int studentId)
    {
        _repository.Enrollments.Add(new(11, 24, "BH24", "Outside", Roles.Student, true));
        var rows = Request().Students!.ToArray();
        rows[2] = new(studentId, "L");

        var result = await Service.SaveAsync(5, new(10, 101, rows));

        Assert.Equal(AttendanceResultCode.RosterChanged, result.Code);
        Assert.Equal(0, _repository.Writes);
    }

    [Fact]
    public async Task Save_RosterChangedSinceRead_RechecksInsideTransaction()
    {
        Assert.True((await Service.GetSheetAsync(5, 10, 101)).Succeeded);
        _repository.BeforeTransaction = () => _repository.Enrollments.RemoveAll(student => student.StudentId == 22);

        var result = await Service.SaveAsync(5, Request());

        Assert.Equal(AttendanceResultCode.RosterChanged, result.Code);
        Assert.Equal(0, _repository.Writes);
    }

    [Fact]
    public async Task Save_TeacherChangedSinceRead_RechecksInsideTransaction()
    {
        Assert.True((await Service.GetSheetAsync(5, 10, 101)).Succeeded);
        _repository.BeforeTransaction = () => _repository.Classes[0] = _repository.Classes[0] with { TeacherId = 6 };

        var result = await Service.SaveAsync(5, Request());

        Assert.Equal(AttendanceResultCode.Forbidden, result.Code);
        Assert.Equal(0, _repository.Writes);
    }

    [Fact]
    public async Task Save_CurrentRoleRevoked_DoesNotTrustPriorRead()
    {
        Assert.True((await Service.GetSheetAsync(5, 10, 101)).Succeeded);
        _repository.BeforeTransaction = () => _repository.RolesByUser[5] = Roles.Student;

        Assert.Equal(AttendanceResultCode.Forbidden, (await Service.SaveAsync(5, Request())).Code);
        Assert.Equal(0, _repository.Writes);
    }

    [Fact]
    public async Task Save_StudentBecomesIneligibleOrChangesRole_RejectsStaleRoster()
    {
        _repository.Enrollments[1] = _repository.Enrollments[1] with { IsEligible = false };
        Assert.Equal(AttendanceResultCode.RosterChanged, (await Service.SaveAsync(5, Request())).Code);
        _repository.Enrollments[1] = _repository.Enrollments[1] with { IsEligible = true, Role = Roles.Teacher };
        Assert.Equal(AttendanceResultCode.RosterChanged, (await Service.SaveAsync(5, Request())).Code);
        Assert.Equal(0, _repository.Writes);
    }

    [Fact]
    public async Task Save_DoesNotDeleteOldMarksOrOtherSessions()
    {
        _repository.SavedMarks[(101, 99)] = "A";
        _repository.SavedMarks[(102, 21)] = "L";

        Assert.True((await Service.SaveAsync(5, Request())).Succeeded);
        Assert.Equal("A", _repository.SavedMarks[(101, 99)]);
        Assert.Equal("L", _repository.SavedMarks[(102, 21)]);
        Assert.Equal(5, _repository.SavedMarks.Count);
    }

    [Fact]
    public async Task Save_EmptyEligibleRoster_RejectsWithoutWrite()
    {
        _repository.Enrollments.Clear();

        Assert.Equal(AttendanceResultCode.RosterChanged, (await Service.SaveAsync(5, Request())).Code);
        Assert.Equal(0, _repository.Writes);
    }

    [Fact]
    public async Task Save_WriteFailsAfterFirstRow_RollsBackAndHidesStorageDetails()
    {
        _repository.SavedMarks[(101, 21)] = "A";
        _repository.FailAfterWrites = 1;

        var result = await Service.SaveAsync(5, Request());

        Assert.Equal(AttendanceResultCode.SaveFailed, result.Code);
        Assert.Single(_repository.SavedMarks);
        Assert.Equal("A", _repository.SavedMarks[(101, 21)]);
        Assert.Equal(0, _repository.Commits);
        Assert.Equal(1, _repository.Rollbacks);
        Assert.DoesNotContain(result.Errors, error => error.Message.Contains("Database"));
    }

    [Theory]
    [InlineData(false, AttendanceResultCode.SaveFailed)]
    [InlineData(true, AttendanceResultCode.DataConflict)]
    public async Task Save_CommitFailure_DoesNotReportSuccess(bool isConflict, AttendanceResultCode expected)
    {
        _repository.FailCommit = !isConflict;
        _repository.ConflictOnCommit = isConflict;

        var result = await Service.SaveAsync(5, Request());

        Assert.Equal(expected, result.Code);
        Assert.Empty(_repository.SavedMarks);
        Assert.Equal(0, _repository.Commits);
        Assert.Equal(1, _repository.Rollbacks);
    }

    [Fact]
    public async Task Read_StorageUnavailable_DoesNotReturnSuccessfulEmptyList()
    {
        _repository.FailRead = true;

        var result = await Service.GetClassesAsync(5);

        Assert.Equal(AttendanceResultCode.DataUnavailable, result.Code);
        Assert.Null(result.Data);
        Assert.DoesNotContain(result.Errors, error => error.Message.Contains("connection"));
    }

    [Fact]
    public async Task ReadAndSave_InvalidStoredStatus_RejectsInsteadOfOverwriting()
    {
        _repository.SavedMarks[(101, 21)] = "INVALID";

        Assert.Equal(AttendanceResultCode.DataConflict, (await Service.GetSheetAsync(5, 10, 101)).Code);
        Assert.Equal(AttendanceResultCode.DataConflict, (await Service.SaveAsync(5, Request())).Code);
        Assert.Equal(0, _repository.Writes);
        Assert.Equal("INVALID", _repository.SavedMarks[(101, 21)]);
    }

    [Fact]
    public async Task ReadAndSave_DuplicateStoredMarks_RejectsInsteadOfSelectingOne()
    {
        _repository.MarksOverride = new[] { new AttendanceMarkDto(21, "P"), new(21, "A") };

        Assert.Equal(AttendanceResultCode.DataConflict, (await Service.GetSheetAsync(5, 10, 101)).Code);
        Assert.Equal(AttendanceResultCode.DataConflict, (await Service.SaveAsync(5, Request())).Code);
        Assert.Equal(0, _repository.Writes);
    }

    [Fact]
    public async Task Save_CancelledDuringWrite_RollsBackAndPropagatesCancellation()
    {
        _repository.CancelOnWrite = true;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service.SaveAsync(5, Request()));
        Assert.Empty(_repository.SavedMarks);
        Assert.Equal(1, _repository.Rollbacks);
    }

    [Fact]
    public async Task Operations_AlreadyCancelled_DoNotStartWriting()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service.GetClassesAsync(5, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service.SaveAsync(5, Request(), cancellation.Token));
        Assert.Equal(0, _repository.Writes);
        Assert.Equal(0, _repository.Commits);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData("  Đến muộn 10 phút  ", "Đến muộn 10 phút")]
    public async Task Save_OptionalNote_NormalizesAndReadsBack(string? submitted, string? expected)
    {
        var request = new SaveAttendanceRequest(10, 101,
            [new(21, "P", submitted), new(22, "A"), new(23, "L")]);

        Assert.True((await Service.SaveAsync(5, request)).Succeeded);
        var sheet = await Service.GetSheetAsync(5, 10, 101);
        Assert.Equal(expected, sheet.Data!.Students.Single(student => student.StudentId == 21).Note);
    }

    [Fact]
    public async Task Save_NoteAtLimit_Accepts_OverLimitRejectsWholeSheet()
    {
        var valid = new string('á', 500);
        var request = new SaveAttendanceRequest(10, 101,
            [new(21, "P", valid), new(22, "A"), new(23, "L")]);
        Assert.True((await Service.SaveAsync(5, request)).Succeeded);
        var writesBefore = _repository.Writes;
        var invalid = new SaveAttendanceRequest(10, 101,
            [new(21, "A", "Đổi ghi chú"), new(22, "P", new string('x', 501)), new(23, "P")]);

        var result = await Service.SaveAsync(5, invalid);

        Assert.Equal(AttendanceResultCode.InvalidRequest, result.Code);
        Assert.Contains(result.Errors, error => error.RowIndex == 1 && error.Field == "Note");
        Assert.Equal(writesBefore, _repository.Writes);
        Assert.Equal(valid, _repository.SavedNotes[(101, 21)]);
        Assert.Equal("P", _repository.SavedMarks[(101, 21)]);
    }

    [Fact]
    public async Task Save_FailedWrite_RollsBackNoteAlongWithStatus()
    {
        _repository.SavedMarks[(101, 21)] = "A";
        _repository.SavedNotes[(101, 21)] = "Ghi chú cũ";
        _repository.FailAfterWrites = 1;
        var request = new SaveAttendanceRequest(10, 101,
            [new(21, "L", "Ghi chú mới"), new(22, "A"), new(23, "L")]);

        Assert.Equal(AttendanceResultCode.SaveFailed, (await Service.SaveAsync(5, request)).Code);
        Assert.Equal("Ghi chú cũ", _repository.SavedNotes[(101, 21)]);
        Assert.Equal("A", _repository.SavedMarks[(101, 21)]);
    }

    private static SaveAttendanceRequest Request(string? first = "P", string? second = "A", string? third = "L")
        => new(10, 101, new[] { new SaveAttendanceStudentRequest(21, first), new(22, second), new(23, third) });
}
