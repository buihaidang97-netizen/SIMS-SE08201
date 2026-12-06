using System.ComponentModel.DataAnnotations;

namespace SIMS.Models;

public class RescheduleSessionViewModel
{
    public static readonly IReadOnlyList<string> Reasons =
    [
        "Giảng viên bận công tác / có việc đột xuất",
        "Bảo trì / điều chuyển phòng học",
        "Điều chỉnh theo kế hoạch đào tạo của nhà trường"
    ];

    public int SessionId { get; set; }

    [Display(Name = "Ngày học mới")]
    [Required(ErrorMessage = "Chọn ngày học mới")]
    [DataType(DataType.Date)]
    public DateTime? NewDate { get; set; }

    [Display(Name = "Ca học mới")]
    [Range(1, 6, ErrorMessage = "Chọn ca học")]
    public int SlotNumber { get; set; }

    [Display(Name = "Phòng học mới")]
    [Range(1, int.MaxValue, ErrorMessage = "Chọn phòng học")]
    public int RoomId { get; set; }

    [Display(Name = "Lý do thay đổi lịch học")]
    [Required(ErrorMessage = "Chọn lý do thay đổi")]
    public string Reason { get; set; } = "";

    // ---- Dữ liệu hiển thị ----
    public ClassSessionEditDto? Session { get; set; }
    public ClassFormOptions Options { get; set; } = ClassFormOptions.Empty;
    public IReadOnlyList<ScheduleConflictDto> Conflicts { get; set; } = [];
}
