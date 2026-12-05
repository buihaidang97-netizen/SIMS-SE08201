namespace SIMS.Models;

public sealed record SaveAttendanceRequest(
    int ClassRoomId, int ClassSessionId, IReadOnlyList<SaveAttendanceStudentRequest>? Students);
