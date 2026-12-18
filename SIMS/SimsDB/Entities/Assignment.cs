// khai báo namespace entity
namespace SIMS.SimsDB.Entities;

// bảng bài tập trong cơ sở dữ liệu
public class Assignment
{
    // mã bài tập
    public int AssignmentId { get; set; }
    // mã lớp được giao bài
    public int ClassId { get; set; }
    // tiêu đề bài tập
    public string Title { get; set; } = "";
    // loại bài tập: tự luận hoặc trắc nghiệm
    public string Type { get; set; } = "Essay";
    // thang điểm tối đa
    public double MaxScore { get; set; }
    // hạn nộp bài
    public DateTime Deadline { get; set; }
    // mô tả, yêu cầu đề bài
    public string? Description { get; set; }
    // đường dẫn file đề đính kèm
    public string? AttachmentPath { get; set; }
    // thời điểm công bố điểm cho sinh viên
    public DateTime? GradesPublishedAt { get; set; }
    // cho sinh viên xem đáp án sau khi nộp bài trắc nghiệm
    public bool ShowAnswers { get; set; }
    // thời điểm tạo bài tập
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
