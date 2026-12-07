namespace SIMS.Models;

public static class ReportTabs
{
    public const string Grades = "grades";
    public const string Attendance = "attendance";
    public const string Courses = "courses";
    public const string Users = "users";

    public static readonly string[] Admin = { Grades, Attendance, Courses, Users };
    public static readonly string[] Teacher = { Grades, Attendance };

    public static string Label(string tab) => tab switch
    {
        Attendance => "Chuyên cần",
        Courses => "Khóa học",
        Users => "Người dùng",
        _ => "Điểm số"
    };
}
