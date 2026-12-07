using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Tests.Unit.Enrollments;

/// <summary>Repository giả lưu trong RAM, đếm lời gọi ghi để kiểm tra "không lưu gì khi bị từ chối".</summary>
internal sealed class FakeEnrollmentRepository : IEnrollmentRepository
{
    public Dictionary<int, EnrollmentClassInfo> Classes { get; } = [];
    public Dictionary<int, EnrollmentStudentInfo> Students { get; } = [];
    public List<Enrollment> Enrollments { get; } = [];
    public HashSet<(int ClassId, int UserId)> LearningData { get; } = [];
    public List<AvailableStudentDto> Available { get; } = [];

    public bool FailNextAdd { get; set; }
    public int AddCalls { get; private set; }
    public int RemoveCalls { get; private set; }
    public int TransactionCalls { get; private set; }
    public (int ClassId, string? Search, int? MajorId, int Take)? LastSearch { get; private set; }

    public Task<EnrollmentClassInfo?> GetClassAsync(int classId) => Task.FromResult(Classes.GetValueOrDefault(classId));

    public Task<int> CountActiveAsync(int classId) =>
        Task.FromResult(Enrollments.Count(e => e.ClassId == classId && e.Status == "Active"));

    public Task<List<int>> GetEnrolledUserIdsAsync(int classId) =>
        Task.FromResult(Enrollments.Where(e => e.ClassId == classId).Select(e => e.UserId).ToList());

    public Task<List<EnrollmentStudentInfo>> GetStudentsAsync(IReadOnlyCollection<int> userIds) =>
        Task.FromResult(Students.Values.Where(s => userIds.Contains(s.UserId)).ToList());

    public Task<(int Total, List<AvailableStudentDto> Students)> SearchAvailableAsync(int classId, string? search, int? majorId, int take)
    {
        LastSearch = (classId, search, majorId, take);
        return Task.FromResult((Available.Count, Available.Take(take).ToList()));
    }

    public Task<List<ClassOptionDto>> GetMajorOptionsAsync() => Task.FromResult(new List<ClassOptionDto> { new(1, "SE"), new(2, "AI") });

    public Task<bool> AddAsync(IReadOnlyList<Enrollment> enrollments)
    {
        AddCalls++;
        if (FailNextAdd)
            return Task.FromResult(false);
        Enrollments.AddRange(enrollments);
        return Task.FromResult(true);
    }

    public Task<Enrollment?> FindAsync(int classId, int userId) =>
        Task.FromResult(Enrollments.FirstOrDefault(e => e.ClassId == classId && e.UserId == userId));

    public Task<bool> HasLearningDataAsync(int classId, int userId) => Task.FromResult(LearningData.Contains((classId, userId)));

    public Task RemoveAsync(Enrollment enrollment)
    {
        RemoveCalls++;
        Enrollments.Remove(enrollment);
        return Task.CompletedTask;
    }

    public async Task<T> InTransactionAsync<T>(Func<Task<T>> work)
    {
        TransactionCalls++;
        return await work();
    }
}
