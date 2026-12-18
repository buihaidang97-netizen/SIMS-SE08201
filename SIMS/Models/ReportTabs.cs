namespace SIMS.Models;

// [CÁC TAB BÁO CÁO] Admin có 4 tab; GV chỉ có 2 tab (Điểm số, Chuyên cần) - PHÂN QUYỀN theo vai trò.
public static class ReportTabs
{
    public const string Grades = "grades";
    public const string Attendance = "attendance";
    public const string Courses = "courses";
    public const string Users = "users";

    public static readonly string[] Admin = { Grades, Attendance, Courses, Users };
    public static readonly string[] Teacher = { Grades, Attendance };

    // Nhãn tiếng Việt của tab.
    public static string Label(string tab) => tab switch
    {
        Attendance => "Chuyên cần",
        Courses => "Khóa học",
        Users => "Người dùng",
        _ => "Điểm số"
    };
}
