// dùng thư viện kiểm tra dữ liệu nhập
using System.ComponentModel.DataAnnotations;
// dùng thư viện MVC (ModelBinder)
using Microsoft.AspNetCore.Mvc;
// dùng thư viện nhận file tải lên
using Microsoft.AspNetCore.Http;

// khai báo namespace model
namespace SIMS.Models;

// dữ liệu form tạo và sửa bài tập
public sealed class AssignmentFormViewModel
{
    // mã bài tập (trống khi tạo mới)
    public int? AssignmentId { get; set; }

    // bắt buộc chọn lớp
    [Range(1, int.MaxValue, ErrorMessage = "Chọn lớp áp dụng")]
    // lớp được giao bài
    public int ClassId { get; set; }

    // bắt buộc nhập tiêu đề
    [Required(ErrorMessage = "Nhập tiêu đề bài tập")]
    // tiêu đề tối đa 200 ký tự
    [StringLength(200, ErrorMessage = "Tiêu đề tối đa 200 ký tự")]
    // tiêu đề bài tập
    public string Title { get; set; } = "";

    // bắt buộc chọn loại bài
    [Required]
    // loại bài tập: tự luận hoặc trắc nghiệm
    public string Type { get; set; } = AssignmentTypes.Essay;

    // bắt buộc chọn hạn nộp
    [Required(ErrorMessage = "Chọn hạn nộp")]
    // hạn nộp bài
    public DateTime? Deadline { get; set; }

    // thang điểm từ 1 đến 1000
    [Range(1, 1000, ErrorMessage = "Thang điểm từ 1 đến 1000")]
    // đọc đúng số thập phân có dấu chấm (vd 7.5)
    [ModelBinder(typeof(InvariantDoubleModelBinder))]
    // thang điểm tối đa
    public double MaxScore { get; set; } = 10;

    // mô tả tối đa 4000 ký tự
    [StringLength(4000, ErrorMessage = "Mô tả tối đa 4000 ký tự")]
    // mô tả, yêu cầu đề bài
    public string? Description { get; set; }

    // cho sinh viên xem đáp án sau khi nộp
    public bool ShowAnswers { get; set; } = true;
    // gỡ file đề hiện tại
    public bool RemoveAttachment { get; set; }
    // file đề đính kèm
    public IFormFile? Attachment { get; set; }

    // danh sách câu hỏi trắc nghiệm
    public List<QuestionFormViewModel> Questions { get; set; } = [];

    // danh sách lớp cho ô chọn lớp
    public IReadOnlyList<CourseClassOptionDto> Classes { get; set; } = [];
    // bài tập đã có sinh viên nộp chưa
    public bool HasSubmissions { get; set; }
    // tên file đề hiện tại
    public string? CurrentAttachmentName { get; set; }

    // đang sửa bài tập hay tạo mới
    public bool IsEdit => AssignmentId.HasValue;

    // chuyển dữ liệu form thành dữ liệu gửi cho service
    public AssignmentSaveRequest ToRequest() => new(AssignmentId, ClassId, Title, Type, Description, Deadline, MaxScore,
        // chuyển từng câu hỏi trên form thành dữ liệu câu hỏi
        ShowAnswers, RemoveAttachment, Questions.Select(q => q.ToInput()).ToList());
}
