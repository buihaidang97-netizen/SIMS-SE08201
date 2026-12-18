namespace SIMS.Models;

// [VIEWMODEL BẢNG CHẤM] -> Views/Grading/Index.cshtml (tạo ở GradingService.GetBoardAsync).
// Bộ lọc (?filter=): all = tất cả, submitted = đã nộp, missing = chưa nộp, wait = chờ chấm.
public sealed class GradingBoardViewModel
{
    public const string FilterAll = "all";
    public const string FilterSubmitted = "submitted";
    public const string FilterMissing = "missing";
    public const string FilterWaiting = "wait";

    public required AssignmentDetailDto Assignment { get; init; }
    public IReadOnlyList<GradingRowDto> Rows { get; init; } = [];
    public string Filter { get; init; } = FilterAll;
    public string? Search { get; init; }

    // Thẻ thống kê: sĩ số, đã nộp, chưa nộp, chờ chấm, đã chấm.
    public int Total { get; init; }
    public int Submitted { get; init; }
    public int Missing { get; init; }
    public int Waiting { get; init; }
    public int Graded { get; init; }

    // Tỉ lệ nộp bài (% trên sĩ số) và tỉ lệ đã chấm (% trên số bài đã nộp) - thanh tiến độ.
    public int SubmitRate => Total == 0 ? 0 : (int)Math.Round(Submitted * 100.0 / Total);
    public int GradeRate => Submitted == 0 ? 0 : (int)Math.Round(Graded * 100.0 / Submitted);
}
