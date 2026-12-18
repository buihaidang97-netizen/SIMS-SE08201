using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

// ============================================================================
// [REPOSITORY BÀI NỘP]  - truy cập bảng submissions, submission_details (EF Core).
// Hàm chính:
//   - ListForStudentAsync  : mọi bài tập của 1 SV kèm bài nộp (LEFT JOIN) -> trang danh sách + bảng điểm SV
//   - GetActiveCreditsAsync: tổng tín chỉ các môn SV đang học
//   - FindAsync / FindByIdAsync : tìm bài nộp (có tracking để sửa)
//   - GetInfoAsync         : thông tin bài nộp + thông tin SV (JOIN users)
//   - GetDetailsAsync      : các câu trả lời quiz của 1 bài nộp
//   - GetGradingRowsAsync  : danh sách dòng cho BẢNG CHẤM (cả SV chưa nộp + SV đã rút lớp nhưng có bài)
//   - TryAddAsync          : thêm bài nộp trong TRANSACTION, CHỐNG NỘP TRÙNG bằng UNIQUE index
// ============================================================================
public class SubmissionRepository : ISubmissionRepository
{
    private readonly SimsDbContext _db;

    public SubmissionRepository(SimsDbContext db)
    {
        _db = db;
    }

    // ---------------- BÀI TẬP CỦA 1 SINH VIÊN ----------------
    public Task<List<StudentAssignmentRowDto>> ListForStudentAsync(int studentId)
    {
        // Các lớp SV đang học (Active).
        var enrolledClasses = _db.ActiveStudentEnrollments().Where(e => e.UserId == studentId).Select(e => e.ClassId);
        return (from assignment in _db.Assignments.AsNoTracking()
                join room in _db.ClassRooms.AsNoTracking() on assignment.ClassId equals room.ClassId
                join subject in _db.Subjects.AsNoTracking() on room.SubjectId equals subject.SubjectId
                // LEFT JOIN bài nộp của SV này (chưa nộp thì submission = null).
                join submission in _db.Submissions.AsNoTracking().Where(s => s.UserId == studentId)
                    on assignment.AssignmentId equals submission.AssignmentId into submissions
                from submission in submissions.DefaultIfEmpty()
                let enrolled = enrolledClasses.Contains(room.ClassId)
                // Lấy bài của lớp đang học, HOẶC bài đã nộp ở lớp đã rút (để SV vẫn xem lại điểm cũ).
                where enrolled || submission != null
                orderby assignment.Deadline descending, assignment.AssignmentId descending
                select new StudentAssignmentRowDto(
                    assignment.AssignmentId, assignment.Title, assignment.Type, room.ClassId, room.Code, subject.Name,
                    assignment.Deadline, assignment.MaxScore, assignment.GradesPublishedAt, enrolled,
                    submission == null ? null : submission.SubmissionId,
                    submission == null ? null : submission.SubmittedAt,
                    submission == null ? null : submission.Score,
                    submission == null ? null : submission.Feedback,
                    submission == null ? null : submission.SubmitFilePath))
            .ToListAsync();
    }

    // Tổng tín chỉ các môn đang học (SUM Subject.Credits); không có lớp nào -> 0.
    public async Task<int> GetActiveCreditsAsync(int studentId) =>
        await (from enrollment in _db.ActiveStudentEnrollments()
               join room in _db.ClassRooms.AsNoTracking() on enrollment.ClassId equals room.ClassId
               join subject in _db.Subjects.AsNoTracking() on room.SubjectId equals subject.SubjectId
               where enrollment.UserId == studentId
               select (int?)subject.Credits).SumAsync() ?? 0;

    // Bài nộp của 1 SV cho 1 bài tập (mỗi SV tối đa 1 bài nộp / bài tập).
    public Task<Submission?> FindAsync(int assignmentId, int studentId) =>
        _db.Submissions.SingleOrDefaultAsync(s => s.AssignmentId == assignmentId && s.UserId == studentId);

    public Task<Submission?> FindByIdAsync(int submissionId) =>
        _db.Submissions.SingleOrDefaultAsync(s => s.SubmissionId == submissionId);

    // Thông tin bài nộp kèm họ tên / mã SV / email (JOIN users) cho trang chấm và trang chi tiết.
    public Task<SubmissionInfoDto?> GetInfoAsync(int submissionId) =>
        (from submission in _db.Submissions.AsNoTracking()
         join user in _db.Users.AsNoTracking() on submission.UserId equals user.UserId
         where submission.SubmissionId == submissionId
         select new SubmissionInfoDto(submission.SubmissionId, submission.AssignmentId, user.UserId, user.FullName,
             user.StudentCode, user.Email, submission.Content, submission.SubmitFilePath, submission.SubmittedAt,
             submission.Score, submission.Feedback, submission.GradedAt, submission.GradedCanvasPath))
        .SingleOrDefaultAsync();

    // Các câu trả lời quiz (bảng submission_details).
    public Task<List<SubmissionDetail>> GetDetailsAsync(int submissionId) =>
        _db.SubmissionDetails.AsNoTracking().Where(d => d.SubmissionId == submissionId).ToListAsync();

    // ---------------- DÒNG DỮ LIỆU CHO BẢNG CHẤM ----------------
    public async Task<List<GradingRowDto>> GetGradingRowsAsync(int assignmentId, int classId)
    {
        var submissions = _db.Submissions.AsNoTracking().Where(s => s.AssignmentId == assignmentId);

        // Phần 1: toàn bộ SV đang học lớp, LEFT JOIN bài nộp -> có cả SV CHƯA NỘP (submission = null).
        var roster = await (from enrollment in _db.ActiveStudentEnrollments()
                            join user in _db.Users.AsNoTracking() on enrollment.UserId equals user.UserId
                            join submission in submissions on user.UserId equals submission.UserId into userSubmissions
                            from submission in userSubmissions.DefaultIfEmpty()
                            where enrollment.ClassId == classId
                            select new GradingRowDto(user.UserId, user.FullName, user.StudentCode, user.Email, true,
                                submission == null ? null : submission.SubmissionId,
                                submission == null ? null : submission.SubmittedAt,
                                submission == null ? null : submission.SubmitFilePath,
                                submission == null ? null : submission.Score))
            .ToListAsync();

        // Phần 2: SV đã nộp nhưng nay KHÔNG còn trong lớp (đã rút) -> vẫn hiện để GV chấm được (InClass = false).
        var rosterIds = roster.Select(r => r.StudentId).ToHashSet();
        var leftClass = await (from submission in submissions
                               join user in _db.Users.AsNoTracking() on submission.UserId equals user.UserId
                               select new GradingRowDto(user.UserId, user.FullName, user.StudentCode, user.Email, false,
                                   submission.SubmissionId, submission.SubmittedAt, submission.SubmitFilePath, submission.Score))
            .ToListAsync();

        // Gộp 2 phần (bỏ trùng), sắp xếp theo họ tên.
        return roster
            .Concat(leftClass.Where(r => !rosterIds.Contains(r.StudentId)))
            .OrderBy(r => r.FullName, StringComparer.CurrentCulture).ThenBy(r => r.StudentId)
            .ToList();
    }

    // ---------------- THÊM BÀI NỘP + CHỐNG NỘP TRÙNG ----------------
    public async Task<bool> TryAddAsync(Submission submission, IReadOnlyList<SubmissionDetail> details)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            // Lần 1: INSERT submission để lấy SubmissionId.
            _db.Submissions.Add(submission);
            await _db.SaveChangesAsync();
            // Lần 2: INSERT các câu trả lời quiz gắn với SubmissionId đó.
            foreach (var detail in details)
                detail.SubmissionId = submission.SubmissionId;
            _db.SubmissionDetails.AddRange(details);
            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
            return true;
        }
        // Mã lỗi SQL Server 2601/2627 = vi phạm UNIQUE index/constraint.
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // Unique (UserId, AssignmentId): một request khác đã nộp trước. Bỏ các entity chưa lưu để không lưu lại sau.
            _db.Entry(submission).State = EntityState.Detached;
            foreach (var detail in details)
                _db.Entry(detail).State = EntityState.Detached;
            return false;
        }
    }

    // Lưu thay đổi trên entity đang track (nộp lại, chấm điểm...).
    public Task SaveChangesAsync() => _db.SaveChangesAsync();
}
