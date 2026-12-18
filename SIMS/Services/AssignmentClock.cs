// dùng thư viện đọc cấu hình
using Microsoft.Extensions.Options;
// dùng các model (cấu hình thông báo)
using SIMS.Models;

// khai báo namespace service
namespace SIMS.Services;

// lấy giờ hiện tại theo giờ Việt Nam để so hạn nộp bài tập
public sealed class AssignmentClock
{
    // nguồn lấy thời gian hệ thống
    private readonly TimeProvider _time;
    // độ lệch múi giờ so với giờ UTC
    private readonly TimeSpan _offset;

    // hàm khởi tạo nhận nguồn thời gian và cấu hình múi giờ
    public AssignmentClock(TimeProvider time, IOptions<AssignmentNotificationOptions> options)
    {
        // lưu nguồn thời gian
        _time = time;
        // lưu độ lệch múi giờ từ cấu hình
        _offset = options.Value.DeadlineUtcOffset;
    }

    // trả về giờ hiện tại theo múi giờ đã cấu hình
    public DateTime Now => _time.GetUtcNow().ToOffset(_offset).DateTime;
}
