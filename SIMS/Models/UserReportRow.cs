namespace SIMS.Models;

// [DÒNG BÁO CÁO NGƯỜI DÙNG - Admin] Mã, họ tên, email, vai trò, trạng thái, ngày tạo.
public sealed record UserReportRow(string? Code, string FullName, string Email, string Role, string Status, DateTime CreatedAt);
