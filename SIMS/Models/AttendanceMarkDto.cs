namespace SIMS.Models;

public sealed record AttendanceMarkDto(int StudentId, string Status, string? Note = null);
