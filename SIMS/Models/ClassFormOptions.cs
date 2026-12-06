namespace SIMS.Models;

// Toàn bộ dữ liệu dropdown cho form mở/sửa lớp và đổi lịch.
public sealed record ClassFormOptions(
    IReadOnlyList<ClassOptionDto> Majors,
    IReadOnlyList<ClassSubjectOptionDto> Subjects,
    IReadOnlyList<ClassOptionDto> Teachers,
    IReadOnlyList<ClassRoomOptionDto> Rooms,
    IReadOnlyList<ClassSlotDto> Slots)
{
    public static ClassFormOptions Empty { get; } = new([], [], [], [], []);
}
