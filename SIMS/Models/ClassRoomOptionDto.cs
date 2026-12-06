namespace SIMS.Models;

// Phòng học trong dropdown, kèm sức chứa để cảnh báo khi lớp đông hơn phòng.
public sealed record ClassRoomOptionDto(int Id, string Label, int? Capacity);
