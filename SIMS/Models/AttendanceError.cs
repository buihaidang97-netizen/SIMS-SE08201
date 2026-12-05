namespace SIMS.Models;

public sealed record AttendanceError(string Message, int? RowIndex = null, string? Field = null);
