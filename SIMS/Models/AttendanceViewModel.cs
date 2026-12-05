using System.ComponentModel.DataAnnotations;

namespace SIMS.Models;

public class AttendanceViewModel
{
    public bool IsPreview { get; set; }

    [Display(Name = "Lớp học")]
    public int? ClassRoomId { get; set; }

    [Display(Name = "Buổi học")]
    public int? ClassSessionId { get; set; }

    public List<AttendanceClassViewModel> Classes { get; set; } = new();
    public List<AttendanceSessionViewModel> Sessions { get; set; } = new();
    public List<AttendanceStudentViewModel> Students { get; set; } = new();
}
