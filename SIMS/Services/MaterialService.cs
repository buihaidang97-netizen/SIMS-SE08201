using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

// ============================================================================
// [SERVICE HỌC LIỆU]  - được MaterialController gọi. URL: /Material
// Tính năng / hàm chính:
//   - GetTeacherPageAsync : trang học liệu của GV (học liệu mình đã đăng + lọc môn/từ khóa)
//   - UploadAsync         : GV ĐĂNG học liệu cho môn của lớp mình dạy (<= 20MB, đuôi trong whitelist)
//   - DeleteAsync         : GV XÓA học liệu do CHÍNH MÌNH đăng
//   - GetStudentPageAsync : trang học liệu của SV, nhóm theo các môn đang học
//   - OpenAsync           : TẢI học liệu có kiểm tra quyền theo vai trò
// Học liệu gắn với MÔN (không gắn lớp) -> mọi lớp của môn đó đều thấy.
// ============================================================================
public class MaterialService : IMaterialService
{
    // Thư mục lưu: App_Data/uploads/materials/
    private const string Folder = "materials";

    private readonly IMaterialRepository _materials;
    // Dùng lại AssignmentRepository để lấy danh sách lớp GV dạy (DRY).
    private readonly IAssignmentRepository _assignments;
    private readonly IFileStorage _files;

    public MaterialService(IMaterialRepository materials, IAssignmentRepository assignments, IFileStorage files)
    {
        _materials = materials;
        _assignments = assignments;
        _files = files;
    }

    // ---------------- TRANG HỌC LIỆU CỦA GV ----------------
    /// <summary>Học liệu giảng viên đã đăng, lọc theo môn/từ khóa, kèm danh sách lớp mình dạy để đăng mới.</summary>
    public async Task<TeacherMaterialsViewModel> GetTeacherPageAsync(int teacherId, string? search, int? subjectId)
    {
        var keyword = search?.Trim();
        var items = await _materials.ListByUploaderAsync(teacherId);
        return new TeacherMaterialsViewModel
        {
            // Lọc theo môn + từ khóa (tiêu đề / mô tả / tên môn).
            Items = items.Where(m => subjectId is not > 0 || m.SubjectId == subjectId)
                .Where(m => Matches(m, keyword)).ToList(),
            // Dropdown lớp để đăng học liệu mới.
            Classes = await _assignments.GetClassOptionsAsync(teacherId),
            Search = keyword,
            SubjectId = subjectId
        };
    }

    // ---------------- ĐĂNG HỌC LIỆU ----------------
    /// <summary>Đăng học liệu cho môn của một lớp giảng viên phụ trách (lưu theo môn để mọi lớp của môn đều thấy).</summary>
    public async Task<CourseworkResult> UploadAsync(int teacherId, int classId, string? title, string? description, UploadedFile? file)
    {
        // PHÂN QUYỀN: lớp được chọn phải nằm trong danh sách lớp GV dạy.
        var room = (await _assignments.GetClassOptionsAsync(teacherId)).FirstOrDefault(c => c.ClassId == classId);
        if (room == null) return CourseworkResult.Forbidden("Bạn chỉ được đăng học liệu cho lớp mình phụ trách.");

        // VALIDATION: tiêu đề bắt buộc <= 191; mô tả <= 1000.
        var cleanTitle = title?.Trim();
        if (string.IsNullOrEmpty(cleanTitle)) return CourseworkResult.Invalid("Nhập tiêu đề học liệu.");
        if (cleanTitle.Length > 191) return CourseworkResult.Invalid("Tiêu đề tối đa 191 ký tự.");
        var cleanDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (cleanDescription?.Length > 1000) return CourseworkResult.Invalid("Mô tả tối đa 1000 ký tự.");

        // Kiểm tra file: <= 20MB, đuôi hợp lệ.
        var fileError = CourseworkFileRules.Validate(file, CourseworkFileRules.MaterialExtensions, CourseworkFileRules.MaterialMaxBytes);
        if (fileError != null) return CourseworkResult.Invalid(fileError);

        // Lưu file rồi tạo bản ghi Material (gắn với MÔN của lớp).
        var path = await _files.SaveAsync(Folder, file!);
        var material = new Material
        {
            SubjectId = room.SubjectId,
            UserId = teacherId,
            Title = cleanTitle,
            Description = cleanDescription,
            FilePath = path
        };
        try
        {
            await _materials.AddAsync(material);
        }
        catch
        {
            // Lỗi DB -> xóa file vừa lưu.
            _files.Delete(path);
            throw;
        }
        return CourseworkResult.Ok(material.MaterialId, $"Đã đăng học liệu cho môn {room.SubjectName}.");
    }

    // ---------------- XÓA HỌC LIỆU ----------------
    /// <summary>Giảng viên chỉ xóa học liệu do chính mình đăng; xóa cả file trên máy chủ.</summary>
    public async Task<CourseworkResult> DeleteAsync(int teacherId, int materialId)
    {
        var material = await _materials.FindAsync(materialId);
        if (material == null) return CourseworkResult.NotFound("Không tìm thấy học liệu.");
        // PHÂN QUYỀN: chỉ người đăng mới được xóa.
        if (material.UserId != teacherId) return CourseworkResult.Forbidden("Bạn chỉ được xóa học liệu do mình đăng.");

        var path = material.FilePath;
        await _materials.RemoveAsync(material);
        // Xóa DB xong mới xóa file.
        _files.Delete(path);
        return CourseworkResult.Ok(materialId, "Đã xóa học liệu.");
    }

    // ---------------- TRANG HỌC LIỆU CỦA SV ----------------
    /// <summary>Học liệu các môn sinh viên đang học (ghi danh Active), nhóm theo môn.</summary>
    public async Task<StudentMaterialsViewModel> GetStudentPageAsync(int studentId, string? search, int? subjectId)
    {
        var keyword = search?.Trim();
        // Các môn SV đang học (qua lớp có Enrollment Active).
        var subjects = await _materials.GetStudentSubjectsAsync(studentId);
        var subjectIds = subjects.Select(s => s.SubjectId).Distinct().ToList();
        var items = subjectIds.Count == 0 ? [] : await _materials.ListBySubjectsAsync(subjectIds);

        // Nhóm theo môn: mỗi nhóm có mã/tên môn, các lớp SV học môn đó, danh sách học liệu khớp từ khóa.
        var groups = subjects
            .GroupBy(s => (s.SubjectId, s.SubjectCode, s.SubjectName))
            .Where(g => subjectId is not > 0 || g.Key.SubjectId == subjectId)
            .Select(g => new MaterialGroup(g.Key.SubjectId, g.Key.SubjectCode, g.Key.SubjectName,
                string.Join(", ", g.Select(s => s.ClassCode).Distinct()),
                items.Where(m => m.SubjectId == g.Key.SubjectId && Matches(m, keyword)).ToList()))
            // Đang tìm kiếm thì ẩn các môn không có kết quả.
            .Where(g => string.IsNullOrEmpty(keyword) || g.Items.Count > 0)
            .ToList();

        return new StudentMaterialsViewModel
        {
            Groups = groups,
            Subjects = subjects.GroupBy(s => s.SubjectId)
                .Select(g => (g.Key, $"{g.First().SubjectCode} — {g.First().SubjectName}")).ToList(),
            Search = keyword,
            SubjectId = subjectId
        };
    }

    // ---------------- TẢI HỌC LIỆU (CÓ PHÂN QUYỀN) ----------------
    /// <summary>Tải học liệu: Admin, giảng viên dạy môn đó hoặc người đăng, sinh viên đang học môn đó.</summary>
    public async Task<StoredFile?> OpenAsync(int actorId, string role, int materialId)
    {
        var material = await _materials.FindAsync(materialId);
        if (material == null) return null;

        var allowed = role switch
        {
            // Admin: luôn được.
            Roles.Admin => true,
            // GV: là người đăng hoặc đang dạy môn đó.
            Roles.Teacher => material.UserId == actorId || await _materials.TeacherTeachesSubjectAsync(actorId, material.SubjectId),
            // SV: đang học môn đó.
            Roles.Student => (await _materials.GetStudentSubjectsAsync(actorId)).Any(s => s.SubjectId == material.SubjectId),
            _ => false
        };
        if (!allowed) return null;

        var stream = _files.OpenRead(material.FilePath);
        var name = StoredFileName.Display(material.FilePath);
        return stream == null ? null : new StoredFile(stream, name, StoredFileName.ContentType(name));
    }

    // Khớp từ khóa với tiêu đề / mô tả / tên môn (không phân biệt hoa thường).
    private static bool Matches(MaterialItemDto item, string? keyword) =>
        string.IsNullOrEmpty(keyword)
        || item.Title.Contains(keyword, StringComparison.CurrentCultureIgnoreCase)
        || (item.Description ?? "").Contains(keyword, StringComparison.CurrentCultureIgnoreCase)
        || item.SubjectName.Contains(keyword, StringComparison.CurrentCultureIgnoreCase);
}
