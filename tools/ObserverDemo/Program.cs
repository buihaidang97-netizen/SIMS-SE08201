using SIMS.Patterns.Observer;

Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.WriteLine("DEMO OBSERVER — chỉ ghi nhận trong bộ nhớ, không gửi thông báo ra ngoài.");
var sink = new InMemoryAssignmentNotificationSink();
using var reminders = new DeadlineReminderScheduler(sink);
var publisher = new AssignmentPublisher(new IAssignmentObserver[] { new StudentNotifier(sink), reminders });
var createdAt = DateTimeOffset.UtcNow;
var assignment = new AssignmentCreatedEvent(Guid.NewGuid(), 100, 10, "Bài tập APDP mẫu", createdAt,
    createdAt.AddHours(1), new[] { 21, 22, 23 });

await publisher.PublishAsync(assignment);
Console.WriteLine($"Sau khi tạo bài tập: {sink.GetNotifications().Count} thông báo bài tập mới.");
Console.WriteLine("Hạn mẫu còn 1 giờ, ngắn hơn khoảng nhắc mặc định 24 giờ nên có thể xử lý nhắc ngay.");
var processed = await reminders.DispatchDueAsync();
Console.WriteLine($"Gọi DispatchDueAsync thủ công: xử lý thành công {processed} nhắc hạn.");
foreach (var notification in sink.GetNotifications())
    Console.WriteLine($"  Sinh viên {notification.StudentId} | {notification.Kind} | {notification.Title}");

await publisher.PublishAsync(assignment);
var retried = await reminders.DispatchDueAsync();
Console.WriteLine($"Thử lại cùng sự kiện: tổng vẫn {sink.GetNotifications().Count} thông báo, {retried} nhắc hạn mới được xử lý.");
Console.WriteLine("Kết thúc demo; dữ liệu bộ nhớ không được giữ lại.");
