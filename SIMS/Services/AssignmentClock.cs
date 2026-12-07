using Microsoft.Extensions.Options;
using SIMS.Models;

namespace SIMS.Services;

/// <summary>
/// "Bây giờ" theo cùng múi giờ với Assignment.Deadline (datetime2 không offset, mặc định giờ Việt Nam).
/// Dùng chung offset cấu hình với helper thông báo để mọi nơi so hạn nộp giống nhau.
/// </summary>
public sealed class AssignmentClock
{
    private readonly TimeProvider _time;
    private readonly TimeSpan _offset;

    public AssignmentClock(TimeProvider time, IOptions<AssignmentNotificationOptions> options)
    {
        _time = time;
        _offset = options.Value.DeadlineUtcOffset;
    }

    public DateTime Now => _time.GetUtcNow().ToOffset(_offset).DateTime;
}
