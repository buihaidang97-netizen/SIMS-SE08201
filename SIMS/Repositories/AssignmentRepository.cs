// dùng thư viện Entity Framework Core
using Microsoft.EntityFrameworkCore;
// dùng các interface
using SIMS.Interfaces;
// dùng các model, dto
using SIMS.Models;
// dùng DbContext của hệ thống
using SIMS.SimsDB;
// dùng các entity
using SIMS.SimsDB.Entities;

// khai báo namespace repository
namespace SIMS.Repositories;

// đọc và ghi dữ liệu bài tập trong cơ sở dữ liệu
public class AssignmentRepository : IAssignmentRepository
{
    // kết nối cơ sở dữ liệu
    private readonly SimsDbContext _db;

    // hàm khởi tạo nhận kết nối cơ sở dữ liệu
    public AssignmentRepository(SimsDbContext db)
    {
        // lưu kết nối cơ sở dữ liệu
        _db = db;
    }

    // lấy danh sách lớp cho ô chọn lớp
    public Task<List<CourseClassOptionDto>> GetClassOptionsAsync(int? teacherId) =>
        // lấy từ bảng lớp học
        (from room in _db.ClassRooms.AsNoTracking()
         // nối với bảng môn học
         join subject in _db.Subjects.AsNoTracking() on room.SubjectId equals subject.SubjectId
         // giảng viên chỉ lấy lớp mình dạy, admin lấy tất cả
         where teacherId == null || room.TeacherId == teacherId
         // sắp xếp theo mã lớp
         orderby room.Code
         // lấy mã lớp, mã môn, tên môn
         select new CourseClassOptionDto(room.ClassId, room.Code, subject.SubjectId, subject.Code, subject.Name))
        // chạy truy vấn và trả về danh sách
        .ToListAsync();

    // kiểm tra lớp có tồn tại và ai là giảng viên phụ trách
    public async Task<(bool Exists, int? TeacherId)> GetClassOwnerAsync(int classId)
    {
        // tìm lớp theo mã lớp
        var room = await _db.ClassRooms.AsNoTracking()
            // lọc đúng lớp cần tìm
            .Where(c => c.ClassId == classId)
            // chỉ lấy mã giảng viên
            .Select(c => new { c.TeacherId })
            // lấy một kết quả hoặc null
            .SingleOrDefaultAsync();
        // trả về lớp có tồn tại không và giảng viên phụ trách
        return room == null ? (false, null) : (true, room.TeacherId);
    }

    // lấy danh sách bài tập có lọc
    public async Task<List<AssignmentListItemDto>> ListAsync(int? teacherId, AssignmentFilter filter)
    {
        // lấy danh sách sinh viên đang học
        var active = _db.ActiveStudentEnrollments();
        // lấy từ khóa tìm kiếm, bỏ khoảng trắng thừa
        var search = filter.Search?.Trim();
        // tạo truy vấn danh sách bài tập
        var query =
            // lấy từ bảng bài tập
            from assignment in _db.Assignments.AsNoTracking()
            // nối với bảng lớp học
            join room in _db.ClassRooms.AsNoTracking() on assignment.ClassId equals room.ClassId
            // nối với bảng môn học
            join subject in _db.Subjects.AsNoTracking() on room.SubjectId equals subject.SubjectId
            // giảng viên chỉ thấy bài tập lớp mình, admin thấy tất cả
            where teacherId == null || room.TeacherId == teacherId
            // lấy bài tập, lớp, môn
            select new { assignment, room, subject };

        // có chọn lớp thì lọc theo lớp
        if (filter.ClassId is > 0)
            // lọc bài tập theo lớp
            query = query.Where(x => x.room.ClassId == filter.ClassId);
        // có chọn loại bài thì lọc theo loại
        if (!string.IsNullOrWhiteSpace(filter.Type))
            // lọc bài tập theo loại
            query = query.Where(x => x.assignment.Type == filter.Type);
        // có nhập từ khóa thì tìm kiếm
        if (!string.IsNullOrEmpty(search))
            // tìm theo tên bài tập hoặc mã lớp
            query = query.Where(x => x.assignment.Title.Contains(search) || x.room.Code.Contains(search));

        // chạy truy vấn và trả về danh sách
        return await query
            // sắp xếp hạn nộp mới nhất lên đầu
            .OrderByDescending(x => x.assignment.Deadline).ThenByDescending(x => x.assignment.AssignmentId)
            // lấy thông tin từng dòng bài tập
            .Select(x => new AssignmentListItemDto(
                // mã, tên, loại bài tập, lớp, môn
                x.assignment.AssignmentId, x.assignment.Title, x.assignment.Type, x.room.ClassId, x.room.Code, x.subject.Name,
                // hạn nộp, thang điểm
                x.assignment.Deadline, x.assignment.MaxScore,
                // đếm sĩ số lớp
                active.Count(e => e.ClassId == x.room.ClassId),
                // đếm số bài đã nộp
                _db.Submissions.Count(s => s.AssignmentId == x.assignment.AssignmentId),
                // đếm số bài đã chấm
                _db.Submissions.Count(s => s.AssignmentId == x.assignment.AssignmentId && s.Score != null)))
            // chạy truy vấn lấy danh sách
            .ToListAsync();
    }

    // lấy chi tiết một bài tập
    public Task<AssignmentDetailDto?> GetDetailAsync(int assignmentId) =>
        // lấy từ bảng bài tập
        (from assignment in _db.Assignments.AsNoTracking()
         // nối với bảng lớp học
         join room in _db.ClassRooms.AsNoTracking() on assignment.ClassId equals room.ClassId
         // nối với bảng môn học
         join subject in _db.Subjects.AsNoTracking() on room.SubjectId equals subject.SubjectId
         // nối với bảng giảng viên
         join teacher in _db.Users.AsNoTracking() on room.TeacherId equals teacher.UserId into teachers
         // lớp chưa có giảng viên vẫn lấy được
         from teacher in teachers.DefaultIfEmpty()
         // lọc đúng bài tập cần xem
         where assignment.AssignmentId == assignmentId
         // lấy thông tin chi tiết bài tập
         select new AssignmentDetailDto(
             // mã bài, lớp, môn, giảng viên
             assignment.AssignmentId, room.ClassId, room.Code, subject.SubjectId, subject.Name, room.TeacherId,
             // tên giảng viên, tiêu đề, loại, mô tả
             teacher == null ? null : teacher.FullName, assignment.Title, assignment.Type, assignment.Description,
             // hạn nộp, thang điểm, file đề, cho xem đáp án
             assignment.Deadline, assignment.MaxScore, assignment.AttachmentPath, assignment.ShowAnswers,
             // thời điểm công bố điểm
             assignment.GradesPublishedAt))
        // lấy một kết quả hoặc null
        .SingleOrDefaultAsync();

    // đếm sĩ số, số bài đã nộp, số bài đã chấm
    public async Task<AssignmentCountsDto> GetCountsAsync(int assignmentId, int classId)
    {
        // đếm sĩ số lớp
        var students = await _db.ActiveStudentEnrollments().CountAsync(e => e.ClassId == classId);
        // đếm số bài đã nộp
        var submitted = await _db.Submissions.CountAsync(s => s.AssignmentId == assignmentId);
        // đếm số bài đã chấm
        var graded = await _db.Submissions.CountAsync(s => s.AssignmentId == assignmentId && s.Score != null);
        // trả về kết quả thống kê
        return new AssignmentCountsDto(students, submitted, graded);
    }

    // lấy danh sách câu hỏi của bài tập
    public Task<List<Question>> GetQuestionsAsync(int assignmentId) =>
        // lấy từ bảng câu hỏi
        _db.Questions.AsNoTracking()
            // lọc câu hỏi của bài tập này
            .Where(q => q.AssignmentId == assignmentId)
            // sắp xếp theo thứ tự tạo
            .OrderBy(q => q.QuestionId)
            // chạy truy vấn lấy danh sách
            .ToListAsync();

    // kiểm tra bài tập đã có sinh viên nộp chưa
    public Task<bool> HasSubmissionsAsync(int assignmentId) =>
        // có ít nhất một bài nộp thì trả về true
        _db.Submissions.AnyAsync(s => s.AssignmentId == assignmentId);

    // tìm bài tập theo id để sửa
    public Task<Assignment?> FindAsync(int assignmentId) =>
        // lấy bài tập hoặc null
        _db.Assignments.SingleOrDefaultAsync(a => a.AssignmentId == assignmentId);

    // thêm bài tập mới kèm câu hỏi
    public async Task AddAsync(Assignment assignment, IReadOnlyList<Question> questions)
    {
        // mở giao dịch để lưu tất cả hoặc không lưu gì
        await using var transaction = await _db.Database.BeginTransactionAsync();
        // thêm bài tập
        _db.Assignments.Add(assignment);
        // lưu bài tập để có mã bài tập
        await _db.SaveChangesAsync();

        // duyệt từng câu hỏi
        foreach (var question in questions)
            // gán mã bài tập cho câu hỏi
            question.AssignmentId = assignment.AssignmentId;
        // thêm các câu hỏi
        _db.Questions.AddRange(questions);
        // lưu các câu hỏi
        await _db.SaveChangesAsync();

        // xác nhận giao dịch
        await transaction.CommitAsync();
    }

    // cập nhật bài tập, có thể thay toàn bộ câu hỏi
    public async Task UpdateAsync(Assignment assignment, IReadOnlyList<Question>? replaceQuestions)
    {
        // mở giao dịch để lưu tất cả hoặc không lưu gì
        await using var transaction = await _db.Database.BeginTransactionAsync();
        // có bộ câu hỏi mới thì thay câu hỏi cũ
        if (replaceQuestions != null)
        {
            // lấy các câu hỏi cũ
            var old = await _db.Questions.Where(q => q.AssignmentId == assignment.AssignmentId).ToListAsync();
            // xóa các câu hỏi cũ
            _db.Questions.RemoveRange(old);
            // duyệt từng câu hỏi mới
            foreach (var question in replaceQuestions)
                // gán mã bài tập cho câu hỏi mới
                question.AssignmentId = assignment.AssignmentId;
            // thêm các câu hỏi mới
            _db.Questions.AddRange(replaceQuestions);
        }

        // lưu thay đổi bài tập và câu hỏi
        await _db.SaveChangesAsync();
        // xác nhận giao dịch
        await transaction.CommitAsync();
    }

    // xóa bài tập cùng câu hỏi và thông báo liên quan
    public async Task DeleteAsync(Assignment assignment)
    {
        // mở giao dịch để xóa tất cả hoặc không xóa gì
        await using var transaction = await _db.Database.BeginTransactionAsync();
        // lấy mã bài tập cần xóa
        var id = assignment.AssignmentId;
        // lấy các mã thông báo bài tập mới của bài này
        var eventIds = await _db.AssignmentNotificationEvents.Where(e => e.AssignmentId == id).Select(e => e.EventId).ToListAsync();

        // xóa thông báo gửi cho sinh viên
        _db.StudentNotifications.RemoveRange(await _db.StudentNotifications.Where(n => n.AssignmentId == id).ToListAsync());
        // xóa nhắc hạn nộp
        _db.AssignmentDeadlineReminders.RemoveRange(await _db.AssignmentDeadlineReminders
            // lọc nhắc hạn của bài tập này
            .Where(r => r.AssignmentId == id || eventIds.Contains(r.SourceEventId)).ToListAsync());
        // xóa danh sách người nhận thông báo
        _db.AssignmentNotificationRecipients.RemoveRange(await _db.AssignmentNotificationRecipients
            // lọc người nhận của các thông báo này
            .Where(r => eventIds.Contains(r.EventId)).ToListAsync());
        // lưu lần xóa thứ nhất
        await _db.SaveChangesAsync();

        // xóa các thông báo bài tập mới
        _db.AssignmentNotificationEvents.RemoveRange(await _db.AssignmentNotificationEvents.Where(e => e.AssignmentId == id).ToListAsync());
        // xóa các câu hỏi của bài tập
        _db.Questions.RemoveRange(await _db.Questions.Where(q => q.AssignmentId == id).ToListAsync());
        // lưu lần xóa thứ hai
        await _db.SaveChangesAsync();

        // xóa bài tập
        _db.Assignments.Remove(assignment);
        // lưu lần xóa cuối
        await _db.SaveChangesAsync();
        // xác nhận giao dịch
        await transaction.CommitAsync();
    }

    // lưu các thay đổi xuống cơ sở dữ liệu
    public Task SaveChangesAsync() => _db.SaveChangesAsync();

    // kiểm tra sinh viên có đang học lớp này không
    public Task<bool> IsActiveStudentAsync(int studentId, int classId) =>
        // tìm sinh viên đang học đúng lớp
        _db.ActiveStudentEnrollments().AnyAsync(e => e.UserId == studentId && e.ClassId == classId);
}
