using SIMS.Interfaces;
using SIMS.Models;
using SIMS.Patterns.EnrollmentRules;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

/// <summary>
/// Ghi danh: Service chỉ điều phối (tải dữ liệu, chạy lần lượt các <see cref="IEnrollmentRule"/>, lưu).
/// Nội dung từng quy tắc nằm ở Patterns/EnrollmentRules – thêm quy tắc không cần sửa class này.
/// </summary>
public class EnrollmentService : IEnrollmentService
{
    // Khối xếp SV chỉ hiện tối đa ngần này dòng; nhập từ khóa để thu hẹp khi danh sách lớn.
    public const int PanelLimit = 100;
    private const string ActiveEnrollment = "Active";

    private readonly IEnrollmentRepository _repo;
    private readonly IReadOnlyList<IEnrollmentRule> _rules;
    private readonly TimeProvider _clock;
    private readonly ILogger<EnrollmentService> _logger;

    public EnrollmentService(IEnrollmentRepository repo, IEnumerable<IEnrollmentRule> rules, TimeProvider clock, ILogger<EnrollmentService> logger)
    {
        _repo = repo;
        _rules = rules.ToList();
        _clock = clock;
        _logger = logger;
    }

    private DateTime Now => _clock.GetLocalNow().DateTime;

    private bool IsClosed(EnrollmentClassInfo c) =>
        ClassStatusRules.Compute(c.StartDate, c.EndDate, Now.Date, c.StoredStatus) == ClassStatusRules.Closed;

    public async Task<EnrollPanelDto?> GetPanelAsync(int classId, string? search, int? majorFilter)
    {
        var classInfo = await _repo.GetClassAsync(classId);
        if (classInfo == null)
            return null;

        var filter = majorFilter ?? classInfo.MajorId;
        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var (total, students) = await _repo.SearchAvailableAsync(classId, search, filter == 0 ? null : filter, PanelLimit);
        var majors = await _repo.GetMajorOptionsAsync();
        return new EnrollPanelDto(!IsClosed(classInfo), search, filter, majors, total, students);
    }

    public async Task<EnrollBatchResult> EnrollAsync(int classId, IReadOnlyCollection<int> userIds)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0)
            return new EnrollBatchResult(EnrollmentResult.Success, []);

        return await _repo.InTransactionAsync(async () =>
        {
            var classInfo = await _repo.GetClassAsync(classId);
            if (classInfo == null)
                return EnrollBatchResult.Fail(EnrollmentResult.ClassNotFound);
            if (IsClosed(classInfo))
                return EnrollBatchResult.Fail(EnrollmentResult.ClassClosed);

            var context = new EnrollmentContext(classInfo, await _repo.CountActiveAsync(classId), await _repo.GetEnrolledUserIdsAsync(classId));
            var students = (await _repo.GetStudentsAsync(ids)).ToDictionary(s => s.UserId);
            var outcomes = new List<EnrollmentOutcomeDto>();
            var toAdd = new List<Enrollment>();

            foreach (var id in ids)
            {
                if (!students.TryGetValue(id, out var student))
                {
                    outcomes.Add(new EnrollmentOutcomeDto(id, null, "#" + id, EnrollmentResult.StudentNotFound));
                    continue;
                }

                var result = Evaluate(context, student);
                outcomes.Add(new EnrollmentOutcomeDto(id, student.StudentCode, student.FullName, result));
                if (result != EnrollmentResult.Success)
                    continue;

                context.Accept(id);
                toAdd.Add(new Enrollment { UserId = id, ClassId = classId, EnrolledAt = Now, Status = ActiveEnrollment });
            }

            if (toAdd.Count > 0 && !await _repo.AddAsync(toAdd))
            {
                _logger.LogWarning("Ghi danh lớp {ClassId} bị trùng do thao tác đồng thời", classId);
                return EnrollBatchResult.Fail(EnrollmentResult.ConcurrencyConflict);
            }

            _logger.LogInformation("Xếp {Accepted}/{Total} SV vào lớp {ClassCode}", toAdd.Count, ids.Count, classInfo.Code);
            return new EnrollBatchResult(EnrollmentResult.Success, outcomes);
        });
    }

    public async Task<EnrollmentResult> RemoveAsync(int classId, int userId)
    {
        var classInfo = await _repo.GetClassAsync(classId);
        if (classInfo == null)
            return EnrollmentResult.ClassNotFound;
        if (IsClosed(classInfo))
            return EnrollmentResult.ClassClosed;

        var enrollment = await _repo.FindAsync(classId, userId);
        if (enrollment == null)
            return EnrollmentResult.NotEnrolled;
        if (await _repo.HasLearningDataAsync(classId, userId))
            return EnrollmentResult.HasLearningData;

        await _repo.RemoveAsync(enrollment);
        _logger.LogInformation("Xóa SV {UserId} khỏi lớp {ClassCode}", userId, classInfo.Code);
        return EnrollmentResult.Success;
    }

    // Dừng ở quy tắc đầu tiên bị vi phạm.
    private EnrollmentResult Evaluate(EnrollmentContext context, EnrollmentStudentInfo student)
    {
        foreach (var rule in _rules)
        {
            var violation = rule.Check(context, student);
            if (violation != null)
                return violation.Value;
        }
        return EnrollmentResult.Success;
    }
}
