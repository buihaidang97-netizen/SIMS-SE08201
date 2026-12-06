using SIMS.Exceptions;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Tests.Fakes;

// Chỉ dùng cho unit test Service; không phải Repository chạy trong ứng dụng.
internal sealed class FakeAttendanceRepository : IAttendanceRepository
{
    private Dictionary<(int SessionId, int StudentId), string>? _pending;
    private Dictionary<(int SessionId, int StudentId), string?>? _pendingNotes;

    public Dictionary<int, string> RolesByUser { get; } = new() { [5] = Roles.Teacher, [6] = Roles.Teacher, [21] = Roles.Student };
    public List<AttendanceClassDto> Classes { get; } = new()
    {
        new(10, "APDP", 5), new(11, "SDLC", 6), new(12, "EMPTY", 5)
    };
    public List<AttendanceSessionDto> Sessions { get; } = new()
    {
        new(101, 10, new(2026, 12, 4)), new(102, 10, new(2026, 12, 2)), new(201, 11, new(2026, 12, 4))
    };
    public List<AttendanceEnrollmentDto> Enrollments { get; } = new()
    {
        new(10, 21, "BH21", "An", Roles.Student, true),
        new(10, 22, "BH22", "Bình", Roles.Student, true),
        new(10, 23, null, "Châu", Roles.Student, true)
    };
    public Dictionary<(int SessionId, int StudentId), string> SavedMarks { get; private set; } = new();
    public Dictionary<(int SessionId, int StudentId), string?> SavedNotes { get; private set; } = new();
    public IReadOnlyList<AttendanceMarkDto>? MarksOverride { get; set; }
    public Action? BeforeTransaction { get; set; }
    public bool FailRead { get; set; }
    public int? FailAfterWrites { get; set; }
    public bool FailCommit { get; set; }
    public bool ConflictOnCommit { get; set; }
    public bool CancelOnWrite { get; set; }
    public int RosterReads { get; private set; }
    public int Writes { get; private set; }
    public int Commits { get; private set; }
    public int Rollbacks { get; private set; }

    public Task<string?> GetUserRoleAsync(int userId, CancellationToken cancellationToken = default)
    {
        CheckRead(cancellationToken);
        return Task.FromResult(RolesByUser.GetValueOrDefault(userId));
    }

    public Task<IReadOnlyList<AttendanceClassDto>> GetClassesAsync(int teacherId, CancellationToken cancellationToken = default)
    {
        CheckRead(cancellationToken);
        // Cố ý trả cả lớp khác để kiểm tra bộ lọc quyền của Service.
        return Task.FromResult<IReadOnlyList<AttendanceClassDto>>(Classes.ToArray());
    }

    public Task<AttendanceClassDto?> GetClassAsync(int classRoomId, CancellationToken cancellationToken = default)
    {
        CheckRead(cancellationToken);
        return Task.FromResult(Classes.FirstOrDefault(item => item.ClassRoomId == classRoomId));
    }

    public Task<IReadOnlyList<AttendanceSessionDto>> GetSessionsAsync(int classRoomId, CancellationToken cancellationToken = default)
    {
        CheckRead(cancellationToken);
        return Task.FromResult<IReadOnlyList<AttendanceSessionDto>>(Sessions.Select(session => session with
        {
            PresentCount = SavedMarks.Count(mark => mark.Key.SessionId == session.ClassSessionId && mark.Value == "P"),
            AbsentCount = SavedMarks.Count(mark => mark.Key.SessionId == session.ClassSessionId && mark.Value == "A"),
            LateCount = SavedMarks.Count(mark => mark.Key.SessionId == session.ClassSessionId && mark.Value == "L")
        }).ToArray());
    }

    public Task<AttendanceSessionDto?> GetSessionAsync(int classSessionId, CancellationToken cancellationToken = default)
    {
        CheckRead(cancellationToken);
        return Task.FromResult(Sessions.FirstOrDefault(item => item.ClassSessionId == classSessionId));
    }

    public Task<IReadOnlyList<AttendanceEnrollmentDto>> GetEnrollmentsAsync(int classRoomId, CancellationToken cancellationToken = default)
    {
        CheckRead(cancellationToken);
        RosterReads++;
        return Task.FromResult<IReadOnlyList<AttendanceEnrollmentDto>>(Enrollments.ToArray());
    }

    public Task<IReadOnlyList<AttendanceMarkDto>> GetMarksAsync(int classSessionId, CancellationToken cancellationToken = default)
    {
        CheckRead(cancellationToken);
        var marks = MarksOverride ?? (_pending ?? SavedMarks).Where(item => item.Key.SessionId == classSessionId)
            .Select(item => new AttendanceMarkDto(item.Key.StudentId, item.Value,
                (_pendingNotes ?? SavedNotes).GetValueOrDefault(item.Key))).ToArray();
        return Task.FromResult(marks);
    }

    public Task<IAttendanceTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_pending != null) throw new InvalidOperationException("Nested transactions are not supported.");
        BeforeTransaction?.Invoke();
        _pending = new(SavedMarks);
        _pendingNotes = new(SavedNotes);
        IAttendanceTransaction transaction = new FakeAttendanceTransaction(() =>
        {
            if (ConflictOnCommit) throw new AttendanceRepositoryException("SQL constraint details", isConflict: true);
            if (FailCommit) throw new AttendanceRepositoryException("Database commit details");
            SavedMarks = new(_pending!);
            SavedNotes = new(_pendingNotes!);
            Commits++;
        }, committed =>
        {
            if (!committed) Rollbacks++;
            _pending = null;
            _pendingNotes = null;
        });
        return Task.FromResult(transaction);
    }

    public Task UpsertAsync(int classSessionId, IReadOnlyList<AttendanceMarkDto> marks, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_pending == null) throw new InvalidOperationException("Writes require an active transaction.");
        if (CancelOnWrite) throw new OperationCanceledException(cancellationToken);
        var staged = 0;
        foreach (var mark in marks)
        {
            _pending[(classSessionId, mark.StudentId)] = mark.Status;
            _pendingNotes![(classSessionId, mark.StudentId)] = mark.Note;
            Writes++;
            if (++staged == FailAfterWrites) throw new AttendanceRepositoryException("Database write details");
        }
        return Task.CompletedTask;
    }

    private void CheckRead(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (FailRead) throw new AttendanceRepositoryException("Database connection details");
    }
}
