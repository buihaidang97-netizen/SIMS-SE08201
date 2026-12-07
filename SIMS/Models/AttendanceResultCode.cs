namespace SIMS.Models;

public enum AttendanceResultCode
{
    Success,
    Forbidden,
    NotFound,
    InvalidRequest,
    RosterChanged,
    DataConflict,
    DataUnavailable,
    SaveFailed,
    /// <summary>Buổi học chưa tới giờ bắt đầu: chưa được điểm danh.</summary>
    SessionNotStarted
}
