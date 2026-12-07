namespace SIMS.Services;

/// <summary>Chuẩn hóa từ khóa và so khớp cho các trang danh sách Admin (Chuyên ngành, Môn học, Lớp học).</summary>
public static class ListSearch
{
    public const int MaxLength = 100;

    /// <summary>Bỏ khoảng trắng hai đầu, rỗng → null, dài quá thì cắt còn 100 ký tự.</summary>
    public static string? Normalize(string? search)
    {
        if (string.IsNullOrWhiteSpace(search)) return null;
        search = search.Trim();
        return search.Length > MaxLength ? search[..MaxLength] : search;
    }

    /// <summary>Không có từ khóa → khớp; có thì khớp khi một trong các trường chứa từ khóa (không phân biệt hoa/thường).</summary>
    public static bool Matches(string? search, params string?[] fields) =>
        search == null || fields.Any(f => f != null && f.Contains(search, StringComparison.CurrentCultureIgnoreCase));
}
