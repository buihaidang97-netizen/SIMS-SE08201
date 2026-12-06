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
    SaveFailed
}
