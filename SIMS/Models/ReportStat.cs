namespace SIMS.Models;

// [1 THẺ THỐNG KÊ] Nhãn, giá trị, tên icon (lucide), ghi chú nhỏ.
public sealed record ReportStat(string Label, string Value, string Icon, string? Note = null);
