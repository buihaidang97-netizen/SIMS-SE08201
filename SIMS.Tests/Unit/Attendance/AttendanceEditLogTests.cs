using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using SIMS.Controllers.Admin;
using SIMS.Models;
using SIMS.Services;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Fakes;
using SIMS.Tests.Unit.Classes;

namespace SIMS.Tests.Unit.Attendance;

/// <summary>
/// Nhật ký sửa điểm danh (HIẾU): AttendanceService ghi khi GV lưu lại phiếu đã có điểm danh và có thay đổi.
/// Lớp 10 (GV 5), buổi 102 ngày 02/12/2026; SV 21 An, 22 Bình, 23 Châu.
/// </summary>
public sealed class AttendanceEditLogTests
{
    private const int Teacher = 5, ClassId = 10, SessionId = 102;
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 10, 0, 0, TimeSpan.FromHours(7));
    private readonly FakeAttendanceRepository _repo = new();
    private readonly FakeAttendanceEditRepository _edits = new();
    private readonly AttendanceService _service;

    public AttendanceEditLogTests()
    {
        _service = new AttendanceService(_repo, new FixedTimeProvider(Now), _edits);
    }

    private static SaveAttendanceRequest Sheet(string an, string binh, string chau, string? noteBinh = null) =>
        new(ClassId, SessionId, [new(21, an, null), new(22, binh, noteBinh), new(23, chau, null)]);

    [Fact]
    public async Task FirstSave_IsNotAnEdit_NoLog()
    {
        Assert.True((await _service.SaveAsync(Teacher, Sheet("P", "P", "P"))).Succeeded);

        Assert.Empty(_edits.Added);
    }

    [Fact]
    public async Task EditWithChanges_LogsOnlyChangedStudents_WithOldAndNew_EditorSessionAndTime()
    {
        await _service.SaveAsync(Teacher, Sheet("P", "P", "P"));

        Assert.True((await _service.SaveAsync(Teacher, Sheet("P", "A", "L", noteBinh: "  Ốm  "))).Succeeded);

        var log = Assert.Single(_edits.Added);
        Assert.Equal((SessionId, ClassId, Teacher, Now), (log.ClassSessionId, log.ClassId, log.EditorId, log.EditedAt));
        Assert.Equal([
            new AttendanceEditChange(22, "BH22", "Bình", "P", "A", null, "Ốm"),
            new AttendanceEditChange(23, null, "Châu", "P", "L", null, null)
        ], log.Changes.OrderBy(c => c.StudentId));
        Assert.Equal("A", _repo.SavedMarks[(SessionId, 22)]);
    }

    [Fact]
    public async Task EditNoteOnly_IsLogged()
    {
        await _service.SaveAsync(Teacher, Sheet("P", "P", "P"));

        await _service.SaveAsync(Teacher, Sheet("P", "P", "P", noteBinh: "Có giấy phép"));

        var change = Assert.Single(Assert.Single(_edits.Added).Changes);
        Assert.Equal((22, "P", "P", (string?)null, "Có giấy phép"), (change.StudentId, change.OldStatus, change.NewStatus, change.OldNote, change.NewNote));
    }

    [Fact]
    public async Task SaveAgainUnchanged_NoLog()
    {
        await _service.SaveAsync(Teacher, Sheet("P", "L", "A"));

        Assert.True((await _service.SaveAsync(Teacher, Sheet("P", "L", "A"))).Succeeded);

        Assert.Empty(_edits.Added);
    }

    [Fact]
    public async Task LogWriteFails_WholeSaveFails_AndIsNotCommitted()
    {
        await _service.SaveAsync(Teacher, Sheet("P", "P", "P"));
        var commits = _repo.Commits;
        _edits.Fail = true;

        var result = await _service.SaveAsync(Teacher, Sheet("A", "P", "P"));

        Assert.Equal(AttendanceResultCode.SaveFailed, result.Code);
        Assert.Equal(commits, _repo.Commits);
        Assert.Equal("P", _repo.SavedMarks[(SessionId, 21)]);
    }

    [Fact]
    public async Task LogService_TrimsSearch_UsesLimit200()
    {
        var page = await new AttendanceEditLogService(_edits).GetRecentAsync("  SE1801  ");

        Assert.Equal(("SE1801", 200), _edits.LastQuery);
        Assert.Equal("SE1801", page.Search);
        Assert.Null((await new AttendanceEditLogService(_edits).GetRecentAsync("   ")).Search);
    }

    [Fact]
    public void AdminPage_IsAdminOnly()
    {
        var attr = Assert.Single(typeof(AttendanceEditsController).GetCustomAttributes<AuthorizeAttribute>(true));
        Assert.Equal(Roles.Admin, attr.Roles);
    }
}
