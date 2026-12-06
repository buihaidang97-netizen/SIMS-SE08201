using SIMS.Models;

namespace SIMS.Tests.Fakes;

public sealed record AttendanceSqlScenario(int TeacherId, int OtherTeacherId, int ClassId, int SessionId, int[] StudentIds)
{
    public SaveAttendanceRequest Request(string status = "P")
        => new(ClassId, SessionId, StudentIds.Select(id => new SaveAttendanceStudentRequest(id, status)).ToArray());
}
