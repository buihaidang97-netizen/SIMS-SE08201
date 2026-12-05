using SIMS.Patterns.Observer;

namespace SIMS.Tests.Fakes;

internal sealed record NotificationScenario(AttendanceSqlScenario Class, int AssignmentId, string StudentEmail, string OtherStudentEmail)
{
    public AssignmentNotification Message(int studentIndex = 0, Guid? eventId = null, AssignmentNotificationKind kind = AssignmentNotificationKind.AssignmentCreated)
        => new(eventId ?? Guid.NewGuid(), AssignmentId, Class.ClassId, Class.StudentIds[studentIndex], kind,
            "Bài tập phân tích yêu cầu", new DateTimeOffset(2026, 12, 20, 23, 59, 0, TimeSpan.FromHours(7)));
}
