namespace SIMS.Models;

public sealed record AttendanceSheetDto(
    AttendanceClassDto Class,
    AttendanceSessionDto Session,
    IReadOnlyList<AttendanceStudentDto> Students);
