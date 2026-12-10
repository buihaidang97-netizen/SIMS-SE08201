using SIMS.Interfaces;
using SIMS.Models;
using SIMS.Services;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Fakes.Coursework;

namespace SIMS.Tests.Unit.Materials;

/// <summary>Học liệu: giảng viên đăng/xóa cho lớp mình dạy, sinh viên chỉ tải được học liệu môn đang học.</summary>
public sealed class MaterialServiceTests
{
    private const int Teacher = 10;
    private const int OtherTeacher = 11;
    private const int Student = 20;
    private const int DroppedStudent = 21;

    private readonly CourseworkTestContext _ctx = new();
    private readonly FakeMaterialRepository _materials;
    private readonly MaterialService _service;

    public MaterialServiceTests()
    {
        _materials = new FakeMaterialRepository(_ctx.Store);
        _service = new MaterialService(_materials, _ctx.Assignments, _ctx.Files);
    }

    [Fact]
    public async Task Upload_ValidFileForOwnClass_SavesMaterialUnderSubjectAndFile()
    {
        var result = await _service.UploadAsync(Teacher, 1, "  Slide chương 1 ", null, FakeFileStorage.Pdf("slide.pdf"));

        Assert.True(result.Succeeded);
        var material = Assert.Single(_materials.Items);
        Assert.Equal(1, material.SubjectId);
        Assert.Equal("Slide chương 1", material.Title);
        Assert.True(_ctx.Files.Files.ContainsKey(material.FilePath));
    }

    [Fact]
    public async Task Upload_ClassOfAnotherTeacher_IsForbiddenAndSavesNothing()
    {
        var result = await _service.UploadAsync(Teacher, 2, "Slide", null, FakeFileStorage.Pdf());

        Assert.Equal(CourseworkResultCode.Forbidden, result.Code);
        Assert.Empty(_materials.Items);
        Assert.Empty(_ctx.Files.Files);
    }

    [Theory]
    [InlineData("", "slide.pdf")]
    [InlineData("Slide", "virus.exe")]
    public async Task Upload_BlankTitleOrBlockedExtension_IsInvalidAndSavesNothing(string title, string fileName)
    {
        var result = await _service.UploadAsync(Teacher, 1, title, null, FakeFileStorage.File(fileName, "nội dung"));

        Assert.Equal(CourseworkResultCode.Invalid, result.Code);
        Assert.Empty(_materials.Items);
        Assert.Empty(_ctx.Files.Files);
    }

    [Fact]
    public async Task Delete_ByUploader_RemovesMaterialAndFile_OtherTeacherIsForbidden()
    {
        await _service.UploadAsync(Teacher, 1, "Slide", null, FakeFileStorage.Pdf());
        var material = _materials.Items.Single();

        var denied = await _service.DeleteAsync(OtherTeacher, material.MaterialId);
        var deleted = await _service.DeleteAsync(Teacher, material.MaterialId);

        Assert.Equal(CourseworkResultCode.Forbidden, denied.Code);
        Assert.True(deleted.Succeeded);
        Assert.Empty(_materials.Items);
        Assert.Contains(material.FilePath, _ctx.Files.Deleted);
    }

    [Fact]
    public async Task Open_EnrolledStudentCanDownload_DroppedStudentCannot()
    {
        await _service.UploadAsync(Teacher, 1, "Slide", null, FakeFileStorage.Pdf("slide.pdf"));
        var id = _materials.Items.Single().MaterialId;

        var enrolled = await _service.OpenAsync(Student, Roles.Student, id);
        var dropped = await _service.OpenAsync(DroppedStudent, Roles.Student, id);

        Assert.NotNull(enrolled);
        Assert.Null(dropped);
    }

    [Fact]
    public async Task StudentPage_ListsMaterialsOfActiveSubjectsOnly()
    {
        await _service.UploadAsync(Teacher, 1, "Slide chương 1", null, FakeFileStorage.Pdf());

        var enrolled = await _service.GetStudentPageAsync(Student, null, null);
        var dropped = await _service.GetStudentPageAsync(DroppedStudent, null, null);

        var group = Assert.Single(enrolled.Groups);
        Assert.Equal("PRO192", group.SubjectCode);
        Assert.Single(group.Items);
        Assert.Empty(dropped.Groups);
    }

    /// <summary>Fake repository học liệu trên dữ liệu chung của module bài tập.</summary>
    private sealed class FakeMaterialRepository(CourseworkStore store) : IMaterialRepository
    {
        public List<Material> Items { get; } = [];

        public Task<List<MaterialItemDto>> ListByUploaderAsync(int teacherId) =>
            Task.FromResult(Items.Where(m => m.UserId == teacherId).Select(ToDto).ToList());

        public Task<List<MaterialItemDto>> ListBySubjectsAsync(IReadOnlyCollection<int> subjectIds) =>
            Task.FromResult(Items.Where(m => subjectIds.Contains(m.SubjectId)).Select(ToDto).ToList());

        public Task<List<StudentSubjectDto>> GetStudentSubjectsAsync(int studentId) =>
            Task.FromResult(store.Enrollments
                .Where(e => e.UserId == studentId && e.Status == "Active")
                .Select(e => store.Classes.Single(c => c.ClassId == e.ClassId))
                .Select(c => (room: c, subject: store.Subjects.Single(s => s.SubjectId == c.SubjectId)))
                .Select(x => new StudentSubjectDto(x.subject.SubjectId, x.subject.Code, x.subject.Name, x.room.Code))
                .ToList());

        public Task<bool> TeacherTeachesSubjectAsync(int teacherId, int subjectId) =>
            Task.FromResult(store.Classes.Any(c => c.TeacherId == teacherId && c.SubjectId == subjectId));

        public Task<Material?> FindAsync(int materialId) =>
            Task.FromResult(Items.FirstOrDefault(m => m.MaterialId == materialId));

        public Task AddAsync(Material material)
        {
            material.MaterialId = store.NextId++;
            Items.Add(material);
            return Task.CompletedTask;
        }

        public Task RemoveAsync(Material material)
        {
            Items.Remove(material);
            return Task.CompletedTask;
        }

        private MaterialItemDto ToDto(Material m)
        {
            var subject = store.Subjects.Single(s => s.SubjectId == m.SubjectId);
            var uploader = store.Users.Single(u => u.UserId == m.UserId);
            return new MaterialItemDto(m.MaterialId, m.Title, m.Description, m.SubjectId, subject.Code, subject.Name,
                m.UserId, uploader.FullName, m.FilePath);
        }
    }
}
