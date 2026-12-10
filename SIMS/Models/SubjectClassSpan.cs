namespace SIMS.Models;

// Thời gian một lớp của môn học (ngày có thể thiếu ở dữ liệu cũ) để service tự tính lớp nào đang học.
public record SubjectClassSpan(int SubjectId, DateTime? StartDate, DateTime? EndDate, int Status);
