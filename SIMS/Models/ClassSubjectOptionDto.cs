namespace SIMS.Models;

// Môn học trong dropdown, kèm ngành để lọc theo ngành đã chọn.
public sealed record ClassSubjectOptionDto(int Id, string Label, int MajorId);
