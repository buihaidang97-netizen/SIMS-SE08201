namespace SIMS.Models;

/// <summary>
/// Trạng thái của một lượt xếp SV vào lớp, dùng chung cho mọi quy tắc. Service cập nhật
/// <see cref="ActiveCount"/> và <see cref="EnrolledUserIds"/> sau mỗi SV được nhận để quy tắc
/// sĩ số / trùng lặp tính đúng cả với các SV trong cùng lô.
/// </summary>
public sealed class EnrollmentContext
{
    public EnrollmentContext(EnrollmentClassInfo classInfo, int activeCount, IEnumerable<int> enrolledUserIds)
    {
        Class = classInfo;
        ActiveCount = activeCount;
        EnrolledUserIds = new HashSet<int>(enrolledUserIds);
    }

    public EnrollmentClassInfo Class { get; }
    public int ActiveCount { get; private set; }
    public HashSet<int> EnrolledUserIds { get; }

    public void Accept(int userId)
    {
        EnrolledUserIds.Add(userId);
        ActiveCount++;
    }
}
