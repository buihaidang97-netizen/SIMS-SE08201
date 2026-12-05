namespace SIMS.Models;

public sealed record AttendanceClassDto(int ClassRoomId, string ClassCode, int TeacherId, string? SubjectName = null);
