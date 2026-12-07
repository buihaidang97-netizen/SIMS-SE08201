namespace SIMS.Models;

/// <summary>Một chip "bộ lọc nhanh" trên trang danh sách: giá trị gửi lên (rỗng = Tất cả), nhãn, icon lucide, số đếm, link khi tắt JS.</summary>
public sealed record ListChip(string Value, string Label, string Icon, int Count, bool Active, string Href);
