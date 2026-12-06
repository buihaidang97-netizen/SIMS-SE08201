# Observer thông báo bài tập và nhắc hạn

Ngọc đã triển khai lõi Observer trong `SIMS/Patterns/Observer/`: sự kiện tạo bài tập được phát tới nhiều subscriber. Cập nhật 2026-12-06: DI ứng dụng chính đăng ký **StudentNotifier** (sink SQL/hộp thư theo [tài liệu 12](12_THONG_BAO_SQL_VA_HOP_THU_SINH_VIEN.md)) và **DeadlineReminderObserver** (scope riêng gọi Service lập lịch SQL hai mốc). Helper sau commit theo [tài liệu 13](13_TICH_HOP_THONG_BAO_SAU_KHI_LUU_BAI_TAP.md); worker tiếp tục xử lý đúng giờ/phục hồi qua cùng Service theo [tài liệu 14](14_NHAC_HAN_24_GIO_VA_2_GIO.md). Đã kiểm chứng cả hai subscriber bằng SQL, kể cả khi một bên lỗi. Sink/scheduler bộ nhớ bên dưới giữ cho demo thủ công, không được đăng ký thay scheduler SQL trong ứng dụng chính; chưa có email/push.

## 1. Các thành phần

| Thành phần | Vai trò |
|---|---|
| [AssignmentCreatedEvent](../SIMS/Patterns/Observer/AssignmentCreatedEvent.cs) | Dữ liệu sự kiện bất biến, chụp danh sách sinh viên tại lúc phát |
| [IAssignmentObserver](../SIMS/Patterns/Observer/IAssignmentObserver.cs) | Hợp đồng subscriber bất đồng bộ |
| [AssignmentPublisher](../SIMS/Patterns/Observer/AssignmentPublisher.cs) | Subscribe/unsubscribe, phát sự kiện tới snapshot các subscriber |
| [StudentNotifier](../SIMS/Patterns/Observer/StudentNotifier.cs) | Tạo thông báo bài tập mới cho từng sinh viên |
| [DeadlineReminderScheduler](../SIMS/Patterns/Observer/DeadlineReminderScheduler.cs) | Lập nhắc hạn và xử lý các mục đã tới giờ khi được gọi |
| [IAssignmentNotificationSink](../SIMS/Patterns/Observer/IAssignmentNotificationSink.cs) | Điểm thay thế bằng kênh lưu/gửi thật sau khi nhóm thống nhất |
| [InMemoryAssignmentNotificationSink](../SIMS/Patterns/Observer/InMemoryAssignmentNotificationSink.cs) | Lưu thông báo và chống trùng trong bộ nhớ cho demo/test |

Publisher và subscriber phụ thuộc interface, có thể thêm subscriber mới mà không sửa logic phát sự kiện. Notifier xử lý thông báo mới; Scheduler xử lý thời điểm nhắc; Sink chịu trách nhiệm tiếp nhận và chống trùng theo khóa. Đây là các ví dụ SRP, DIP và OCP gắn với Observer trong phần báo cáo M3.

## 2. Hợp đồng với module bài tập của Thắng

| Trường sự kiện | Quy định phiên bản đầu |
|---|---|
| `EventId` | Guid khác rỗng, tạo một lần cho sự kiện; giữ nguyên khi thử lại cùng sự kiện |
| `AssignmentId`, `ClassRoomId` | Khóa int dương, đã map Assignment.AssignmentId và ClassRoom.ClassId |
| `Title` | Không rỗng, trim khoảng trắng hai đầu |
| `CreatedAt`, `DueAt` | `DateTimeOffset` có offset rõ ràng; hạn nộp phải sau lúc tạo |
| `StudentIds` | Danh sách người nhận lấy từ ghi danh hợp lệ của lớp phía server; mã dương, loại trùng, chụp bản sao chỉ đọc |

Lớp chưa có sinh viên được phép có danh sách rỗng. Helper SQL tự đọc người nhận từ server, không nhận roster/tiêu đề/hạn từ form; Thắng chỉ cần truyền actorUserId và assignmentId sau commit. StudentNotifier dùng sink SQL kiểm tra quan hệ/role/ghi danh trước khi lưu; DeadlineReminderObserver dùng Service trong scope riêng để đối chiếu lịch đã lưu. Tiêu đề tối đa 500 ký tự; datetime2 được diễn giải theo offset cấu hình.

Đã có `IAssignmentNotificationService.PublishCreatedAsync(actorUserId, assignmentId)` cho Thắng gọi **sau commit/dispose bài tập**. Helper đọc dữ liệu từ SQL, chốt EventId/nội dung/người nhận bền vững rồi gọi Publisher; xem [tài liệu 13](13_TICH_HOP_THONG_BAO_SAU_KHI_LUU_BAI_TAP.md). Không phát từ điểm danh. Service/Controller tạo bài tập của Thắng vẫn chưa có để ghép; chưa tự phát từ seed hoặc tạo thông báo giả trong SIMS.

Ví dụ ghép các thành phần với sink bộ nhớ:

```csharp
var sink = new InMemoryAssignmentNotificationSink();
using var reminders = new DeadlineReminderScheduler(sink);
var publisher = new AssignmentPublisher(new IAssignmentObserver[]
{
    new StudentNotifier(sink),
    reminders
});

// Sau khi lưu bài tập thành công và lấy danh sách sinh viên hợp lệ:
var assignmentCreated = new AssignmentCreatedEvent(
    eventId, assignmentId, classRoomId, title, createdAt, dueAt, studentIds);
await publisher.PublishAsync(assignmentCreated, cancellationToken);

// Riêng demo RAM cần dispatch thủ công; ứng dụng chính có worker SQL ở tài liệu14.
await reminders.DispatchDueAsync(cancellationToken);
```

Các biến trong ví dụ là dữ liệu do module nguồn cung cấp, không phải tên thuộc tính Entity đã được nhóm chốt.

## 3. Quy tắc phát và xử lý lỗi

- Đăng ký cùng một instance subscriber nhiều lần chỉ được ghi nhận một lần. Hai instance khác nhau vẫn là hai subscriber.
- Publisher chụp snapshot trước khi phát. Subscribe/unsubscribe trong lúc xử lý có hiệu lực ở lần publish tiếp theo.
- Thực hiện lần lượt theo danh sách đăng ký. Subscriber lỗi vẫn cho subscriber còn lại chạy; cuối cùng trả `AggregateException` chứa các lỗi gốc.
- StudentNotifier cũng thử các sinh viên còn lại nếu một người lỗi, rồi gom lỗi cuối cùng. Hiệu ứng đã thành công không bị rollback toàn bộ.
- Hủy theo `CancellationToken` của caller dừng xử lý tiếp. `OperationCanceledException` không gắn với việc caller hủy được ghi nhận như lỗi subscriber/kênh gửi.
- Khóa thông báo là `EventId + Kind + StudentId`. Thử lại cùng sự kiện qua sink bộ nhớ không tạo bản trùng; cùng khóa nhưng nội dung khác bị từ chối, không ghi đè bản cũ.

Guid mới là sự kiện mới và có thể tạo thông báo mới cho cùng bài tập. Module nguồn phải giữ EventId khi retry và không dùng lại EventId cho nội dung đã sửa. Publisher không tự retry hoặc giữ một hàng đợi bền vững. Lỗi publish sau commit không có nghĩa bài tập chưa được lưu; khi tích hợp cần ghi log/kết quả xử lý và chọn cơ chế retry/outbox phù hợp thay vì tạo lại bài tập.

## 4. Quy tắc nhắc hạn

Phiên bản đầu chọn **nhắc trước 24 giờ** theo mặc định, cho phép cấu hình `leadTime` dương. Mốc nhắc không sớm hơn thời điểm tạo bài: bài có hạn dưới 24 giờ sẽ đủ điều kiện nhắc ngay từ lúc tạo, khi caller gọi dispatch. Chính sách này cần được nhóm xác nhận khi tích hợp nghiệp vụ thực.

`TimeProvider` có thể được truyền vào để test bằng đồng hồ giả, không cần chờ thời gian thật. Mỗi mục được xét bằng thời điểm hiện tại trước khi gọi sink: chỉ xử lý khi đã tới mốc nhắc và chưa chạm hạn nộp. Mục tới/quá hạn được loại khỏi hàng chờ; không gọi sink để nhắc muộn. Không có bảo đảm về thời điểm email tới người nhận vì chưa có kênh gửi thật.

Các lần lập lịch/dispatch được tuần tự hóa để tránh hai lượt xử lý cùng một nhắc. Mục xử lý thành công không được gửi lại trong vòng đời Scheduler; mục lỗi giữ lại cho lượt dispatch tiếp theo. Kết quả `int` là số mục được sink tiếp nhận thành công trong lượt gọi, không phải bằng chứng người dùng đã đọc thông báo.

Scheduler **RAM của demo** không có timer/lưu lịch qua restart hoặc đối chiếu đổi hạn; không được đăng ký vào main. Main đã có lịch SQL, subscriber và worker xử lý hai mốc/đổi hạn/chống trùng/rollback, xem tài liệu14. Các quy tắc vòng đời của scheduler RAM: không gọi ngược vào cùng Scheduler từ sink lúc dispatch; giải phóng instance sau khi thao tác đang chạy kết thúc.

## 5. Demo không cần database

```powershell
dotnet run --project tools/ObserverDemo/ObserverDemo.csproj
```

Demo terminal dùng .NET 10 và liên kết chính mã Observer trong SIMS. Một bài tập mẫu có ba người nhận, hạn sau một giờ: publish tạo ba thông báo mới; gọi dispatch thủ công tạo ba nhắc hạn. Thử lại cùng sự kiện vẫn có tổng sáu thông báo. Không có thông báo bên ngoài hoặc dữ liệu được lưu sau khi demo kết thúc.

## 6. Kiểm thử

Các test nằm trong `SIMS.Tests/Unit/AssignmentCreatedEventTests.cs`, `AssignmentPublisherTests.cs`, `StudentNotifierTests.cs`, `DeadlineReminderSchedulerTests.cs`. Đã chạy **30 ca qua, 0 lỗi** trên project .NET 10 liên kết mã/test gốc:

```powershell
dotnet restore tools/Observer.Tests/Observer.Tests.csproj --configfile tools/ObserverDemo/NuGet.Config
dotnet test tools/Observer.Tests/Observer.Tests.csproj --no-restore
```

Lệnh demo dùng package đã restore; máy mới cần restore package test trước. Các project demo .NET10 chỉ liên kết lõi bộ nhớ, loại DeadlineReminderObserver vì subscriber này thuộc DI/SQL của web. Solution chính .NET11 đã chạy được; hướng dẫn test hiện hành ở tài liệu17.

Các test demo trên xác nhận lõi/sink RAM. Lịch SQL/worker và hai subscriber có test riêng trong solution chính, gồm lỗi, rollback, thử lại, đổi hạn và hai mốc; không cộng test demo trùng mã vào số test của solution. Email/push vẫn ngoài phạm vi hiện tại.
