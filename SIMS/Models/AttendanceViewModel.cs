using System.ComponentModel.DataAnnotations;

namespace SIMS.Models;

public class AttendanceViewModel
{
    public bool IsPreview { get; set; }
    public string Search { get; set; } = "";
    public string Status { get; set; } = "";
    public bool AllClasses { get; set; }

    public IReadOnlyList<AttendanceSessionViewModel> FilteredSessions
    {
        get
        {
            var classes = Classes.ToDictionary(item => item.ClassRoomId);
            var numbers = Sessions.GroupBy(item => item.ClassRoomId)
                .SelectMany(group => group.OrderBy(item => item.SessionDate).ThenBy(item => item.ClassSessionId)
                    .Select((item, index) => new { item.ClassSessionId, Number = index + 1 }))
                .ToDictionary(item => item.ClassSessionId, item => item.Number);
            return Sessions.Where(session =>
            {
                if (Status == "done" && !session.HasAttendance || Status == "open" && session.HasAttendance) return false;
                if (Search.Length == 0) return true;
                classes.TryGetValue(session.ClassRoomId, out var classroom);
                var text = string.Join(" ", classroom?.ClassCode, classroom?.SubjectName, session.TimeLabel,
                    session.Room, session.ScheduleLabel, session.SessionDate.ToString("dd/MM/yyyy"), $"Buổi {numbers[session.ClassSessionId]}");
                return text.Contains(Search, StringComparison.OrdinalIgnoreCase);
            }).ToArray();
        }
    }

    [Display(Name = "Lớp học")]
    public int? ClassRoomId { get; set; }

    [Display(Name = "Buổi học")]
    public int? ClassSessionId { get; set; }

    public List<AttendanceClassViewModel> Classes { get; set; } = new();
    public List<AttendanceSessionViewModel> Sessions { get; set; } = new();
    public List<AttendanceStudentViewModel> Students { get; set; } = new();
}
