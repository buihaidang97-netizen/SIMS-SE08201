using SIMS.Exceptions;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

public class AttendanceService : IAttendanceService
{
    private readonly IAttendanceRepository _repository;
    private readonly TimeProvider _clock;
    private readonly IAttendanceEditRepository? _edits;

    // clock / edits tùy chọn để các nơi tạo service thủ công (test cũ) vẫn chạy; DI truyền bản đã đăng ký.
    public AttendanceService(IAttendanceRepository repository, TimeProvider? clock = null, IAttendanceEditRepository? edits = null)
    {
        _repository = repository;
        _clock = clock ?? TimeProvider.System;
        _edits = edits;
    }

    /// <summary>Giờ Việt Nam hiện tại (giống nhãn trạng thái buổi học).</summary>
    private DateTime VietnamNow => _clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)).DateTime;

    /// <summary>Buổi đã tới giờ bắt đầu ca thì mới được điểm danh; buổi đã qua vẫn sửa được.</summary>
    private bool IsOpen(AttendanceSessionDto session) => VietnamNow >= session.OpensAt;

    /// <summary>Chỉ trả lớp phụ trách sau khi xác nhận vai trò hiện tại của người dùng.</summary>
    public Task<AttendanceResult<IReadOnlyList<AttendanceClassDto>>> GetClassesAsync(int actorUserId, CancellationToken cancellationToken = default)
        => ReadAsync<IReadOnlyList<AttendanceClassDto>>(async () =>
        {
            if (!await IsTeacherAsync(actorUserId, cancellationToken)) return Forbidden<IReadOnlyList<AttendanceClassDto>>();

            var classes = await _repository.GetClassesAsync(actorUserId, cancellationToken);
            return AttendanceResult<IReadOnlyList<AttendanceClassDto>>.Success(classes
                .Where(item => item.TeacherId == actorUserId)
                .DistinctBy(item => item.ClassRoomId).OrderBy(item => item.ClassCode)
                .ThenBy(item => item.ClassRoomId).ToArray());
        }, cancellationToken);

    /// <summary>Kiểm tra lớp thuộc quyền giảng viên trước khi tải danh sách buổi học.</summary>
    public Task<AttendanceResult<IReadOnlyList<AttendanceSessionDto>>> GetSessionsAsync(int actorUserId, int classRoomId, CancellationToken cancellationToken = default)
        => ReadAsync<IReadOnlyList<AttendanceSessionDto>>(async () =>
        {
            var access = await GetAuthorizedClassAsync(actorUserId, classRoomId, cancellationToken);
            if (!access.Succeeded) return CopyFailure<AttendanceClassDto, IReadOnlyList<AttendanceSessionDto>>(access);

            var sessions = await _repository.GetSessionsAsync(classRoomId, cancellationToken);
            return AttendanceResult<IReadOnlyList<AttendanceSessionDto>>.Success(sessions
                .Where(item => item.ClassRoomId == classRoomId).DistinctBy(item => item.ClassSessionId)
                .OrderBy(item => item.SessionDate).ThenBy(item => item.ClassSessionId)
                .Select(item => item with { IsOpen = IsOpen(item) }).ToArray());
        }, cancellationToken);

    /// <summary>Tải phiếu đúng lớp/buổi, chỉ gồm sinh viên ghi danh hợp lệ; chưa có bản ghi thì giữ null.</summary>
    public Task<AttendanceResult<AttendanceSheetDto>> GetSheetAsync(int actorUserId, int classRoomId, int classSessionId, CancellationToken cancellationToken = default)
        => ReadAsync(() => LoadSheetAsync(actorUserId, classRoomId, classSessionId, cancellationToken), cancellationToken);

    /// <summary>Đọc lại quyền/ghi danh và kiểm tra cả danh sách trong giao dịch; chỉ commit khi mọi dòng hợp lệ.</summary>
    public async Task<AttendanceResult<int>> SaveAsync(int actorUserId, SaveAttendanceRequest? request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (actorUserId <= 0) return Forbidden<int>();
        if (request == null) return AttendanceResult<int>.Failure(AttendanceResultCode.InvalidRequest, new AttendanceError("Thiếu dữ liệu điểm danh."));

        try
        {
            await using var transaction = await _repository.BeginTransactionAsync(cancellationToken);
            var sheet = await LoadSheetAsync(actorUserId, request.ClassRoomId, request.ClassSessionId, cancellationToken);
            if (!sheet.Succeeded) return CopyFailure<AttendanceSheetDto, int>(sheet);
            if (!sheet.Data!.Session.IsOpen)
                return AttendanceResult<int>.Failure(AttendanceResultCode.SessionNotStarted, new AttendanceError(
                    $"Buổi học chưa bắt đầu, chưa thể điểm danh. Mở điểm danh từ {sheet.Data.Session.OpensAt:HH:mm dd/MM/yyyy}."));

            var rows = request.Students?.ToArray();
            if (rows == null || rows.Length == 0)
                return AttendanceResult<int>.Failure(AttendanceResultCode.InvalidRequest, new AttendanceError("Danh sách điểm danh không được rỗng.", Field: nameof(request.Students)));

            var errors = new List<AttendanceError>();
            var seen = new HashSet<int>();
            for (var index = 0; index < rows.Length; index++)
            {
                var row = rows[index];
                if (row == null)
                {
                    errors.Add(new AttendanceError("Thiếu dữ liệu sinh viên.", index, "StudentId"));
                    continue;
                }
                if (row.StudentId <= 0)
                    errors.Add(new AttendanceError("Mã định danh sinh viên không hợp lệ.", index, nameof(row.StudentId)));
                else if (!seen.Add(row.StudentId))
                    errors.Add(new AttendanceError("Sinh viên xuất hiện nhiều lần trong danh sách.", index, nameof(row.StudentId)));
                if (!IsValidStatus(row.Status))
                    errors.Add(new AttendanceError("Chọn trạng thái P, A hoặc L cho sinh viên.", index, nameof(row.Status)));
                if (row.Note?.Length > 500)
                    errors.Add(new AttendanceError("Ghi chú không được quá 500 ký tự.", index, nameof(row.Note)));
            }
            if (errors.Count > 0)
                return AttendanceResult<int>.Failure(AttendanceResultCode.InvalidRequest, errors.ToArray());

            var eligibleIds = sheet.Data!.Students.Select(student => student.StudentId).ToHashSet();
            if (!eligibleIds.SetEquals(seen))
                return AttendanceResult<int>.Failure(AttendanceResultCode.RosterChanged, new AttendanceError("Danh sách sinh viên đã thay đổi hoặc có người không đủ điều kiện. Hãy tải lại phiếu điểm danh."));

            var marks = rows.Select(row => new AttendanceMarkDto(row.StudentId, row.Status!,
                string.IsNullOrWhiteSpace(row.Note) ? null : row.Note.Trim())).ToArray();
            await _repository.UpsertAsync(request.ClassSessionId, marks, cancellationToken);
            await LogEditAsync(actorUserId, request, sheet.Data!, marks, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return AttendanceResult<int>.Success(marks.Length);
        }
        catch (AttendanceRepositoryException exception)
        {
            return AttendanceResult<int>.Failure(
                exception.IsConflict ? AttendanceResultCode.DataConflict : AttendanceResultCode.SaveFailed,
                new AttendanceError("Không thể lưu điểm danh. Hãy tải lại dữ liệu và thử lại."));
        }
    }

    /// <summary>
    /// Phiếu đã có điểm danh trước đó mà lần này đổi trạng thái/ghi chú → ghi nhật ký sửa (cùng giao dịch) để Admin xem.
    /// Lần điểm danh đầu tiên hoặc lưu lại y nguyên thì không ghi.
    /// </summary>
    private async Task LogEditAsync(int actorUserId, SaveAttendanceRequest request, AttendanceSheetDto before,
        IReadOnlyList<AttendanceMarkDto> marks, CancellationToken cancellationToken)
    {
        if (_edits == null || before.Students.All(student => student.Status == null)) return;
        var previous = before.Students.ToDictionary(student => student.StudentId);
        var changes = marks.Select(mark => (Mark: mark, Old: previous[mark.StudentId]))
            .Where(item => item.Old.Status != item.Mark.Status || item.Old.Note != item.Mark.Note)
            .Select(item => new AttendanceEditChange(item.Mark.StudentId, item.Old.StudentCode, item.Old.FullName,
                item.Old.Status, item.Mark.Status, item.Old.Note, item.Mark.Note))
            .ToArray();
        if (changes.Length == 0) return;
        await _edits.AddAsync(new AttendanceEditRecord(request.ClassSessionId, request.ClassRoomId, actorUserId, _clock.GetUtcNow(), changes),
            cancellationToken);
    }

    private async Task<bool> IsTeacherAsync(int actorUserId, CancellationToken cancellationToken)
        => actorUserId > 0 && await _repository.GetUserRoleAsync(actorUserId, cancellationToken) == Roles.Teacher;

    private async Task<AttendanceResult<AttendanceClassDto>> GetAuthorizedClassAsync(int actorUserId, int classRoomId, CancellationToken cancellationToken)
    {
        if (!await IsTeacherAsync(actorUserId, cancellationToken)) return Forbidden<AttendanceClassDto>();
        if (classRoomId <= 0)
            return AttendanceResult<AttendanceClassDto>.Failure(AttendanceResultCode.InvalidRequest, new AttendanceError("Chọn lớp học hợp lệ.", Field: "ClassRoomId"));

        var classroom = await _repository.GetClassAsync(classRoomId, cancellationToken);
        if (classroom == null)
            return AttendanceResult<AttendanceClassDto>.Failure(AttendanceResultCode.NotFound, new AttendanceError("Không tìm thấy lớp học."));
        if (classroom.TeacherId != actorUserId) return Forbidden<AttendanceClassDto>();
        return AttendanceResult<AttendanceClassDto>.Success(classroom);
    }

    private async Task<AttendanceResult<AttendanceSheetDto>> LoadSheetAsync(int actorUserId, int classRoomId, int classSessionId, CancellationToken cancellationToken)
    {
        var access = await GetAuthorizedClassAsync(actorUserId, classRoomId, cancellationToken);
        if (!access.Succeeded) return CopyFailure<AttendanceClassDto, AttendanceSheetDto>(access);
        if (classSessionId <= 0)
            return AttendanceResult<AttendanceSheetDto>.Failure(AttendanceResultCode.InvalidRequest, new AttendanceError("Chọn buổi học hợp lệ.", Field: "ClassSessionId"));

        var session = await _repository.GetSessionAsync(classSessionId, cancellationToken);
        if (session == null)
            return AttendanceResult<AttendanceSheetDto>.Failure(AttendanceResultCode.NotFound, new AttendanceError("Không tìm thấy buổi học."));
        if (session.ClassRoomId != classRoomId)
            return AttendanceResult<AttendanceSheetDto>.Failure(AttendanceResultCode.InvalidRequest, new AttendanceError("Buổi học không thuộc lớp đã chọn."));

        var enrollments = await _repository.GetEnrollmentsAsync(classRoomId, cancellationToken);
        var marks = await _repository.GetMarksAsync(classSessionId, cancellationToken);
        if (marks.Any(mark => mark.StudentId <= 0 || !IsValidStatus(mark.Status) || mark.Note?.Length > 500)
            || marks.Select(mark => mark.StudentId).Distinct().Count() != marks.Count)
        {
            return AttendanceResult<AttendanceSheetDto>.Failure(AttendanceResultCode.DataConflict, new AttendanceError("Dữ liệu điểm danh hiện có không hợp lệ. Cần kiểm tra trước khi tiếp tục."));
        }

        var savedMarks = marks.ToDictionary(mark => mark.StudentId);
        var students = enrollments.Where(student => student.ClassRoomId == classRoomId && student.StudentId > 0
                && student.IsEligible && student.Role == Roles.Student)
            .DistinctBy(student => student.StudentId).OrderBy(student => student.FullName).ThenBy(student => student.StudentId)
            .Select(student => new AttendanceStudentDto(student.StudentId, student.StudentCode, student.FullName,
                savedMarks.GetValueOrDefault(student.StudentId)?.Status,
                savedMarks.GetValueOrDefault(student.StudentId)?.Note)).ToArray();

        return AttendanceResult<AttendanceSheetDto>.Success(new(access.Data!, session with { IsOpen = IsOpen(session) }, students));
    }

    private static bool IsValidStatus(string? status) => status is "P" or "A" or "L";

    private static AttendanceResult<T> Forbidden<T>()
        => AttendanceResult<T>.Failure(AttendanceResultCode.Forbidden, new AttendanceError("Bạn không có quyền điểm danh lớp này."));

    private static AttendanceResult<TTarget> CopyFailure<TSource, TTarget>(AttendanceResult<TSource> source)
        => AttendanceResult<TTarget>.Failure(source.Code, source.Errors.ToArray());

    private static async Task<AttendanceResult<T>> ReadAsync<T>(Func<Task<AttendanceResult<T>>> operation, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            return await operation();
        }
        catch (AttendanceRepositoryException exception)
        {
            return AttendanceResult<T>.Failure(
                exception.IsConflict ? AttendanceResultCode.DataConflict : AttendanceResultCode.DataUnavailable,
                new AttendanceError("Không thể tải dữ liệu điểm danh. Vui lòng thử lại."));
        }
    }
}
