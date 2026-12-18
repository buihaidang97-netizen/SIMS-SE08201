    using System.Globalization;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.Patterns.Factory;

namespace SIMS.Services;

// ============================================================================
// [SERVICE BÁO CÁO - THỐNG KÊ]  - được ReportController gọi.
// Tính năng / hàm chính:
//   - GetPageAsync : dữ liệu trang /Report theo TAB (thẻ thống kê + biểu đồ + bảng)
//   - ExportAsync  : XUẤT CSV/PDF -> dùng FACTORY PATTERN (_exporters.Create(format))
//   - Normalize    : làm sạch bộ lọc (tab hợp lệ theo vai trò, đảo ngày nếu From > To...)
//   - BuildAsync   : dựng bảng + thẻ thống kê + biểu đồ cho từng tab:
//                    Điểm số (mặc định) | Chuyên cần | Khóa học (Admin) | Người dùng (Admin)
// PHÂN QUYỀN DỮ LIỆU: Admin -> scope = null (toàn trường); GV -> scope = Id GV (chỉ lớp mình).
// ============================================================================
public class ReportService : IReportService
{
    // Định dạng số kiểu Việt Nam (vd 1.234 ; 7,50).
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

    private readonly IReportRepository _reports;          // truy vấn dữ liệu báo cáo
    private readonly IReportExporterFactory _exporters;   // FACTORY tạo bộ xuất CSV/PDF
    private readonly AssignmentClock _clock;              // thời điểm xuất báo cáo

    public ReportService(IReportRepository reports, IReportExporterFactory exporters, AssignmentClock clock)
    {
        _reports = reports;
        _exporters = exporters;
        _clock = clock;
    }

    // ======================== TRANG BÁO CÁO ========================
    /// <summary>
    /// Trang thống kê theo tab. Admin xem toàn trường và có thêm tab Khóa học/Người dùng;
    /// giảng viên chỉ xem Điểm số/Chuyên cần của lớp mình phụ trách.
    /// </summary>
    public async Task<ReportPageViewModel> GetPageAsync(int actorId, bool isAdmin, ReportFilter filter)
    {
        var normalized = Normalize(filter, isAdmin);
        // scope = null: Admin xem tất cả; scope = actorId: GV chỉ xem lớp mình.
        int? scope = isAdmin ? null : actorId;
        var (table, stats, charts) = await BuildAsync(normalized, scope);
        return new ReportPageViewModel
        {
            Filter = normalized,
            // Dữ liệu cho các dropdown lọc (GV chỉ thấy lớp/môn của mình).
            Options = await _reports.GetOptionsAsync(scope),
            Table = table,
            // Admin có 4 tab, GV có 2 tab.
            Tabs = isAdmin ? ReportTabs.Admin : ReportTabs.Teacher,
            Stats = stats,
            Charts = charts,
            IsAdmin = isAdmin
        };
    }

    // ======================== XUẤT FILE (FACTORY PATTERN) ========================
    /// <summary>Factory chọn exporter theo định dạng (csv/pdf); định dạng khác ném NotSupportedException trước khi truy vấn.</summary>
    public async Task<ReportFile> ExportAsync(int actorId, bool isAdmin, ReportFilter filter, string? format)
    {
        // BƯỚC 1 - FACTORY: "csv" -> CsvReportExporter, "pdf" -> PdfReportExporter. Gọi trước để định dạng sai thì khỏi truy vấn DB.
        var exporter = _exporters.Create(format);
        // BƯỚC 2 - Dựng đúng bảng của tab + bộ lọc đang xem (cùng hàm BuildAsync với trang web -> dữ liệu xuất khớp màn hình).
        var normalized = Normalize(filter, isAdmin);
        var (table, _, _) = await BuildAsync(normalized, isAdmin ? null : actorId);
        // BƯỚC 3 - Tên file: vd "bao-cao-diem-so-20261212-1630.csv".
        var fileName = $"{table.FileBaseName}-{table.GeneratedAt:yyyyMMdd-HHmm}{exporter.FileExtension}";
        // BƯỚC 4 - Exporter chuyển bảng thành byte[]; service không cần biết là CSV hay PDF (đa hình).
        return new ReportFile(exporter.Export(table), exporter.ContentType, fileName);
    }

    // LÀM SẠCH BỘ LỌC: tab không hợp lệ với vai trò -> về tab Điểm số; From > To thì đảo lại; Id <= 0 coi như không lọc;
    // lọc theo giảng viên chỉ dành cho Admin (GV không được xem lớp của GV khác).
    private static ReportFilter Normalize(ReportFilter filter, bool isAdmin)
    {
        var tabs = isAdmin ? ReportTabs.Admin : ReportTabs.Teacher;
        var from = filter.From?.Date;
        var to = filter.To?.Date;
        // Hoán đổi bằng tuple nếu người dùng nhập ngược.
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

    // ======================== DỰNG DỮ LIỆU THEO TAB ========================
    // Trả về 3 thứ: bảng (ReportTable - cũng là dữ liệu để xuất file), thẻ thống kê (ReportStat), biểu đồ (ReportChart).
    private async Task<(ReportTable Table, List<ReportStat> Stats, List<ReportChart> Charts)> BuildAsync(ReportFilter filter, int? teacherId)
    {
        var now = _clock.Now;
        var subtitle = Subtitle(filter);
        switch (filter.Tab)
        {
            // ---------- TAB CHUYÊN CẦN ----------
            case ReportTabs.Attendance:
            {
                var rows = await _reports.GetAttendanceRowsAsync(filter, teacherId);
                // Đếm theo trạng thái: P = có mặt, L = đi muộn, A = vắng.
                var present = rows.Count(r => r.Status == "P");
                var late = rows.Count(r => r.Status == "L");
                var absent = rows.Count(r => r.Status == "A");
                // Tỉ lệ đi học = (có mặt + đi muộn) / tổng lượt × 100.
                var rate = rows.Count == 0 ? 0 : (present + late) * 100.0 / rows.Count;
                // Tỉ lệ đi học theo từng lớp (cho biểu đồ cột).
                var byClass = rows.GroupBy(r => r.ClassCode).OrderBy(g => g.Key)
                    .Select(g => (g.Key, Rate: g.Count(r => r.Status != "A") * 100.0 / g.Count())).ToList();
                return (new ReportTable("Báo cáo chuyên cần", "bao-cao-chuyen-can",
                        ["Ngày", "Lớp", "Môn", "Mã SV", "Sinh viên", "Trạng thái"],
                        rows.Select(r => (IReadOnlyList<string>)[r.Date.ToString("dd/MM/yyyy"), r.ClassCode, r.SubjectName,
                            r.StudentCode ?? "", r.StudentName, AttendanceLabel(r.Status)]).ToList(), now, subtitle),
                    // 4 thẻ thống kê (tiêu đề, giá trị, tên icon lucide).
                    [
                        new("Lượt điểm danh", rows.Count.ToString("N0", Vi), "clipboard-check"),
                        new("Tỉ lệ đi học", $"{rate:0.#}%", "percent", "Có mặt + đi muộn"),
                        new("Đi muộn", late.ToString("N0", Vi), "clock"),
                        new("Vắng", absent.ToString("N0", Vi), "user-x")
                    ],
                    // 2 biểu đồ: tròn (phân bố trạng thái) + cột (tỉ lệ theo lớp). Vẽ bằng Chart.js ở report-charts.js.
                    [
                        new("doughnut", "Phân bố trạng thái", ["Có mặt", "Đi muộn", "Vắng"], [present, late, absent]),
                        new("bar", "Tỉ lệ đi học theo lớp (%)", byClass.Select(c => c.Key).ToList(), byClass.Select(c => Math.Round(c.Rate, 1)).ToList())
                    ]);
            }
            // ---------- TAB KHÓA HỌC (chỉ Admin) ----------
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
            // ---------- TAB NGƯỜI DÙNG (chỉ Admin) ----------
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
            // ---------- TAB ĐIỂM SỐ (mặc định) ----------
            default:
            {
                var rows = await _reports.GetGradeRowsAsync(filter, teacherId);
                // Điểm đã quy về thang 10 (Score10 = Score × 10 / MaxScore - xem GradeReportRow).
                var scores = rows.Select(r => r.Score10).ToList();
                var average = scores.Count == 0 ? (double?)null : scores.Average();
                // Đạt = từ 5/10 trở lên.
                var passed = scores.Count(s => s >= 5);
                // PHỔ ĐIỂM: chia 5 khoảng điểm và đếm số bài mỗi khoảng.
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
                    // Thẻ: số bài đã chấm, điểm TB, tỉ lệ đạt, điểm cao nhất.
                    [
                        new("Bài đã chấm", rows.Count.ToString("N0", Vi), "file-check"),
                        new("Điểm TB (thang 10)", average?.ToString("0.00", Vi) ?? "—", "trending-up"),
                        new("Tỉ lệ đạt", scores.Count == 0 ? "—" : $"{passed * 100.0 / scores.Count:0.#}%", "badge-check", "Từ 5/10 trở lên"),
                        new("Cao nhất", scores.Count == 0 ? "—" : scores.Max().ToString("0.00", Vi), "trophy")
                    ],
                    // Biểu đồ: phổ điểm + điểm TB theo lớp.
                    [
                        new("bar", "Phổ điểm (thang 10)", bands, counts),
                        new("bar", "Điểm TB theo lớp (thang 10)", byClass.Select(g => g.Key).ToList(),
                            byClass.Select(g => Math.Round(g.Average(r => r.Score10), 2)).ToList())
                    ]);
            }
        }
    }

    // Dòng mô tả khoảng thời gian (in dưới tiêu đề bảng và trong file PDF).
    private static string? Subtitle(ReportFilter filter)
    {
        if (filter.From == null && filter.To == null) return "Toàn bộ thời gian";
        return $"Từ {filter.From?.ToString("dd/MM/yyyy") ?? "đầu"} đến {filter.To?.ToString("dd/MM/yyyy") ?? "nay"}";
    }

    // Đổi mã điểm danh -> chữ tiếng Việt.
    private static string AttendanceLabel(string status) => status switch
    {
        "P" => "Có mặt",
        "L" => "Đi muộn",
        "A" => "Vắng",
        _ => status
    };

    // Đổi mã vai trò -> chữ tiếng Việt.
    private static string RoleLabel(string role) => role switch
    {
        SimsDB.Entities.Roles.Admin => "Quản trị",
        SimsDB.Entities.Roles.Teacher => "Giảng viên",
        SimsDB.Entities.Roles.Student => "Sinh viên",
        _ => role
    };
}
