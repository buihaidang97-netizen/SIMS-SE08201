using System.Globalization;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.Patterns.Factory;

namespace SIMS.Services;

public class ReportService : IReportService
{
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

    private readonly IReportRepository _reports;
    private readonly IReportExporterFactory _exporters;
    private readonly AssignmentClock _clock;

    public ReportService(IReportRepository reports, IReportExporterFactory exporters, AssignmentClock clock)
    {
        _reports = reports;
        _exporters = exporters;
        _clock = clock;
    }

    /// <summary>
    /// Trang thống kê theo tab. Admin xem toàn trường và có thêm tab Khóa học/Người dùng;
    /// giảng viên chỉ xem Điểm số/Chuyên cần của lớp mình phụ trách.
    /// </summary>
    public async Task<ReportPageViewModel> GetPageAsync(int actorId, bool isAdmin, ReportFilter filter)
    {
        var normalized = Normalize(filter, isAdmin);
        int? scope = isAdmin ? null : actorId;
        var (table, stats, charts) = await BuildAsync(normalized, scope);
        return new ReportPageViewModel
        {
            Filter = normalized,
            Options = await _reports.GetOptionsAsync(scope),
            Table = table,
            Tabs = isAdmin ? ReportTabs.Admin : ReportTabs.Teacher,
            Stats = stats,
            Charts = charts,
            IsAdmin = isAdmin
        };
    }

    /// <summary>Factory chọn exporter theo định dạng (csv/pdf); định dạng khác ném NotSupportedException trước khi truy vấn.</summary>
    public async Task<ReportFile> ExportAsync(int actorId, bool isAdmin, ReportFilter filter, string? format)
    {
        var exporter = _exporters.Create(format);
        var normalized = Normalize(filter, isAdmin);
        var (table, _, _) = await BuildAsync(normalized, isAdmin ? null : actorId);
        var fileName = $"{table.FileBaseName}-{table.GeneratedAt:yyyyMMdd-HHmm}{exporter.FileExtension}";
        return new ReportFile(exporter.Export(table), exporter.ContentType, fileName);
    }

    private static ReportFilter Normalize(ReportFilter filter, bool isAdmin)
    {
        var tabs = isAdmin ? ReportTabs.Admin : ReportTabs.Teacher;
        var from = filter.From?.Date;
        var to = filter.To?.Date;
        if (from != null && to != null && from > to) (from, to) = (to, from);
        return new ReportFilter
        {
            Tab = tabs.Contains(filter.Tab) ? filter.Tab : ReportTabs.Grades,
            From = from,
            To = to,
            MajorId = filter.MajorId is > 0 ? filter.MajorId : null,
            SubjectId = filter.SubjectId is > 0 ? filter.SubjectId : null,
            ClassId = filter.ClassId is > 0 ? filter.ClassId : null,
            TeacherId = isAdmin && filter.TeacherId is > 0 ? filter.TeacherId : null
        };
    }

    private async Task<(ReportTable Table, List<ReportStat> Stats, List<ReportChart> Charts)> BuildAsync(ReportFilter filter, int? teacherId)
    {
        var now = _clock.Now;
        var subtitle = Subtitle(filter);
        switch (filter.Tab)
        {
            case ReportTabs.Attendance:
            {
                var rows = await _reports.GetAttendanceRowsAsync(filter, teacherId);
                var present = rows.Count(r => r.Status == "P");
                var late = rows.Count(r => r.Status == "L");
                var absent = rows.Count(r => r.Status == "A");
                var rate = rows.Count == 0 ? 0 : (present + late) * 100.0 / rows.Count;
                var byClass = rows.GroupBy(r => r.ClassCode).OrderBy(g => g.Key)
                    .Select(g => (g.Key, Rate: g.Count(r => r.Status != "A") * 100.0 / g.Count())).ToList();
                return (new ReportTable("Báo cáo chuyên cần", "bao-cao-chuyen-can",
                        ["Ngày", "Lớp", "Môn", "Mã SV", "Sinh viên", "Trạng thái"],
                        rows.Select(r => (IReadOnlyList<string>)[r.Date.ToString("dd/MM/yyyy"), r.ClassCode, r.SubjectName,
                            r.StudentCode ?? "", r.StudentName, AttendanceLabel(r.Status)]).ToList(), now, subtitle),
                    [
                        new("Lượt điểm danh", rows.Count.ToString("N0", Vi), "clipboard-check"),
                        new("Tỉ lệ đi học", $"{rate:0.#}%", "percent", "Có mặt + đi muộn"),
                        new("Đi muộn", late.ToString("N0", Vi), "clock"),
                        new("Vắng", absent.ToString("N0", Vi), "user-x")
                    ],
                    [
                        new("doughnut", "Phân bố trạng thái", ["Có mặt", "Đi muộn", "Vắng"], [present, late, absent]),
                        new("bar", "Tỉ lệ đi học theo lớp (%)", byClass.Select(c => c.Key).ToList(), byClass.Select(c => Math.Round(c.Rate, 1)).ToList())
                    ]);
            }
            case ReportTabs.Courses:
            {
                var rows = await _reports.GetCourseRowsAsync(filter);
                var scored = rows.Where(r => r.AverageScore10 != null).ToList();
                return (new ReportTable("Báo cáo khóa học theo ngành", "bao-cao-khoa-hoc",
                        ["Mã ngành", "Ngành", "Số môn", "Số lớp", "Sinh viên", "Điểm TB (thang 10)"],
                        rows.Select(r => (IReadOnlyList<string>)[r.MajorCode, r.MajorName, r.SubjectCount.ToString(), r.ClassCount.ToString(),
                            r.StudentCount.ToString(), r.AverageScore10?.ToString("0.00", Vi) ?? "—"]).ToList(), now, subtitle),
                    [
                        new("Ngành", rows.Count.ToString(), "graduation-cap"),
                        new("Môn học", rows.Sum(r => r.SubjectCount).ToString(), "book-open"),
                        new("Lớp học", rows.Sum(r => r.ClassCount).ToString(), "school"),
                        new("Sinh viên", rows.Sum(r => r.StudentCount).ToString("N0", Vi), "users")
                    ],
                    [
                        new("bar", "Sinh viên theo ngành", rows.Select(r => r.MajorCode).ToList(), rows.Select(r => (double)r.StudentCount).ToList()),
                        new("bar", "Điểm TB theo ngành (thang 10)", scored.Select(r => r.MajorCode).ToList(),
                            scored.Select(r => Math.Round(r.AverageScore10!.Value, 2)).ToList())
                    ]);
            }
            case ReportTabs.Users:
            {
                var rows = await _reports.GetUserRowsAsync(filter);
                var byRole = rows.GroupBy(r => r.Role).OrderBy(g => g.Key).ToList();
                return (new ReportTable("Báo cáo người dùng", "bao-cao-nguoi-dung",
                        ["Mã", "Họ tên", "Email", "Vai trò", "Trạng thái", "Ngày tạo"],
                        rows.Select(r => (IReadOnlyList<string>)[r.Code ?? "", r.FullName, r.Email, RoleLabel(r.Role), r.Status,
                            r.CreatedAt.ToString("dd/MM/yyyy")]).ToList(), now, subtitle),
                    [
                        new("Tổng tài khoản", rows.Count.ToString("N0", Vi), "users"),
                        new("Sinh viên", rows.Count(r => r.Role == SimsDB.Entities.Roles.Student).ToString("N0", Vi), "graduation-cap"),
                        new("Giảng viên", rows.Count(r => r.Role == SimsDB.Entities.Roles.Teacher).ToString("N0", Vi), "presentation"),
                        new("Đang hoạt động", rows.Count(r => r.Status == SimsDB.Entities.UserStatuses.Active).ToString("N0", Vi), "user-check")
                    ],
                    [
                        new("doughnut", "Tài khoản theo vai trò", byRole.Select(g => RoleLabel(g.Key)).ToList(), byRole.Select(g => (double)g.Count()).ToList())
                    ]);
            }
            default:
            {
                var rows = await _reports.GetGradeRowsAsync(filter, teacherId);
                var scores = rows.Select(r => r.Score10).ToList();
                var average = scores.Count == 0 ? (double?)null : scores.Average();
                var passed = scores.Count(s => s >= 5);
                string[] bands = ["< 5", "5 – 6.5", "6.5 – 8", "8 – 9", "≥ 9"];
                double[] counts =
                [
                    scores.Count(s => s < 5), scores.Count(s => s is >= 5 and < 6.5), scores.Count(s => s is >= 6.5 and < 8),
                    scores.Count(s => s is >= 8 and < 9), scores.Count(s => s >= 9)
                ];
                var byClass = rows.GroupBy(r => r.ClassCode).OrderBy(g => g.Key).ToList();
                return (new ReportTable("Báo cáo điểm số", "bao-cao-diem-so",
                        ["Sinh viên", "Mã SV", "Lớp", "Môn", "Bài tập", "Điểm", "Thang 10", "Ngày chấm"],
                        rows.Select(r => (IReadOnlyList<string>)[r.StudentName, r.StudentCode ?? "", r.ClassCode, r.SubjectName, r.AssignmentTitle,
                            $"{r.Score.ToString("0.##", Vi)}/{r.MaxScore.ToString("0.##", Vi)}", r.Score10.ToString("0.00", Vi),
                            r.GradedAt?.ToString("dd/MM/yyyy") ?? ""]).ToList(), now, subtitle),
                    [
                        new("Bài đã chấm", rows.Count.ToString("N0", Vi), "file-check"),
                        new("Điểm TB (thang 10)", average?.ToString("0.00", Vi) ?? "—", "trending-up"),
                        new("Tỉ lệ đạt", scores.Count == 0 ? "—" : $"{passed * 100.0 / scores.Count:0.#}%", "badge-check", "Từ 5/10 trở lên"),
                        new("Cao nhất", scores.Count == 0 ? "—" : scores.Max().ToString("0.00", Vi), "trophy")
                    ],
                    [
                        new("bar", "Phổ điểm (thang 10)", bands, counts),
                        new("bar", "Điểm TB theo lớp (thang 10)", byClass.Select(g => g.Key).ToList(),
                            byClass.Select(g => Math.Round(g.Average(r => r.Score10), 2)).ToList())
                    ]);
            }
        }
    }

    private static string? Subtitle(ReportFilter filter)
    {
        if (filter.From == null && filter.To == null) return "Toàn bộ thời gian";
        return $"Từ {filter.From?.ToString("dd/MM/yyyy") ?? "đầu"} đến {filter.To?.ToString("dd/MM/yyyy") ?? "nay"}";
    }

    private static string AttendanceLabel(string status) => status switch
    {
        "P" => "Có mặt",
        "L" => "Đi muộn",
        "A" => "Vắng",
        _ => status
    };

    private static string RoleLabel(string role) => role switch
    {
        SimsDB.Entities.Roles.Admin => "Quản trị",
        SimsDB.Entities.Roles.Teacher => "Giảng viên",
        SimsDB.Entities.Roles.Student => "Sinh viên",
        _ => role
    };
}
