namespace SIMS.Models;

/// <summary>Bộ lọc nhanh trang Quản lý môn học.</summary>
public enum SubjectQuickFilter
{
    All,
    /// <summary>Có ghi môn tiên quyết.</summary>
    HasPrerequisite,
    /// <summary>Chưa mở lớp nào.</summary>
    NoClasses,
    /// <summary>Có ít nhất 1 lớp đang học (trạng thái tính theo ngày như ClassStatusRules).</summary>
    Teaching
}
