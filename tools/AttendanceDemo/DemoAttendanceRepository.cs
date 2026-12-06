using SIMS.Interfaces;
using SIMS.Models;

namespace SIMS.AttendanceDemo;

public sealed class DemoAttendanceRepository : IAttendanceRepository
{
    private readonly DemoAttendanceStore _store;
    private Dictionary<(int SessionId, int StudentId), string>? _pending;
    private Dictionary<(int SessionId, int StudentId), string?>? _pendingNotes;
    private bool _committed;

    public DemoAttendanceRepository(DemoAttendanceStore store)
    {
        _store = store;
    }

    public Task<string?> GetUserRoleAsync(int userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_store.UserRoles.GetValueOrDefault(userId));
    }

    public Task<IReadOnlyList<AttendanceClassDto>> GetClassesAsync(int teacherId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<AttendanceClassDto>>(_store.Classes.Where(item => item.TeacherId == teacherId).ToArray());
    }

    public Task<AttendanceClassDto?> GetClassAsync(int classRoomId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_store.Classes.FirstOrDefault(item => item.ClassRoomId == classRoomId));
    }

    public async Task<IReadOnlyList<AttendanceSessionDto>> GetSessionsAsync(int classRoomId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sessions = new List<AttendanceSessionDto>();
        foreach (var session in _store.Sessions.Where(item => item.ClassRoomId == classRoomId))
        {
            var marks = await GetMarksAsync(session.ClassSessionId, cancellationToken);
            sessions.Add(session with
            {
                PresentCount = marks.Count(mark => mark.Status == "P"),
                AbsentCount = marks.Count(mark => mark.Status == "A"),
                LateCount = marks.Count(mark => mark.Status == "L")
            });
        }
        return sessions;
    }

    public Task<AttendanceSessionDto?> GetSessionAsync(int classSessionId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_store.Sessions.FirstOrDefault(item => item.ClassSessionId == classSessionId));
    }

    public Task<IReadOnlyList<AttendanceEnrollmentDto>> GetEnrollmentsAsync(int classRoomId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<AttendanceEnrollmentDto>>(_store.Enrollments.Where(item => item.ClassRoomId == classRoomId).ToArray());
    }

    public async Task<IReadOnlyList<AttendanceMarkDto>> GetMarksAsync(int classSessionId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_pending != null) return ProjectMarks(_pending, _pendingNotes!, classSessionId);
        await _store.Gate.WaitAsync(cancellationToken);
        try { return ProjectMarks(_store.Marks, _store.Notes, classSessionId); }
        finally { _store.Gate.Release(); }
    }

    public async Task<IAttendanceTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_pending != null) throw new InvalidOperationException("Nested transactions are not supported.");
        await _store.Gate.WaitAsync(cancellationToken);
        try
        {
            _pending = new(_store.Marks);
            _pendingNotes = new(_store.Notes);
            _committed = false;
            return new DemoAttendanceTransaction(() =>
            {
                _store.Marks = new(_pending!);
                _store.Notes = new(_pendingNotes!);
                _committed = true;
            }, () =>
            {
                _pending = null;
                _pendingNotes = null;
                _committed = false;
                _store.Gate.Release();
            });
        }
        catch
        {
            _store.Gate.Release();
            throw;
        }
    }

    public Task UpsertAsync(int classSessionId, IReadOnlyList<AttendanceMarkDto> marks, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_pending == null || _committed) throw new InvalidOperationException("Writes require an uncommitted transaction.");
        foreach (var mark in marks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _pending[(classSessionId, mark.StudentId)] = mark.Status;
            _pendingNotes![(classSessionId, mark.StudentId)] = mark.Note;
        }
        return Task.CompletedTask;
    }

    private static IReadOnlyList<AttendanceMarkDto> ProjectMarks(Dictionary<(int SessionId, int StudentId), string> source,
        Dictionary<(int SessionId, int StudentId), string?> notes, int sessionId)
        => source.Where(item => item.Key.SessionId == sessionId)
            .Select(item => new AttendanceMarkDto(item.Key.StudentId, item.Value, notes.GetValueOrDefault(item.Key))).ToArray();
}
