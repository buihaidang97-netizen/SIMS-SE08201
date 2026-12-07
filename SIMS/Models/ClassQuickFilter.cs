namespace SIMS.Models;

/// <summary>Bộ lọc nhanh trang Quản lý lớp học (Admin). Trạng thái theo ClassStatusRules (tính theo ngày).</summary>
public enum ClassQuickFilter
{
    All,
    Ongoing,
    NotStarted,
    Closed,
    /// <summary>Sĩ số đang học ≥ sức chứa.</summary>
    Full,
    /// <summary>Chưa phân công giảng viên.</summary>
    NoTeacher
}
