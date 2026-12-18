namespace SIMS.Models;

// [BỘ LỌC DANH SÁCH BÀI TẬP CỦA SV] Search (tên bài/môn), ClassId, Type - lọc ở SubmissionService.GetAssignmentsAsync.
public sealed class StudentAssignmentFilter
{
    public string? Search { get; set; }
    public int? ClassId { get; set; }
    public string? Type { get; set; }
}
