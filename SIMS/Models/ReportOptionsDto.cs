namespace SIMS.Models;

// [DỮ LIỆU CÁC DROPDOWN LỌC BÁO CÁO] Ngành, môn, lớp, giảng viên (giảng viên chỉ có với Admin).
public sealed record ReportOptionsDto(
    IReadOnlyList<ReportOptionItem> Majors,
    IReadOnlyList<ReportOptionItem> Subjects,
    IReadOnlyList<ReportOptionItem> Classes,
    IReadOnlyList<ReportOptionItem> Teachers);
