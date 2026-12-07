namespace SIMS.Models;

public sealed record UserReportRow(string? Code, string FullName, string Email, string Role, string Status, DateTime CreatedAt);
