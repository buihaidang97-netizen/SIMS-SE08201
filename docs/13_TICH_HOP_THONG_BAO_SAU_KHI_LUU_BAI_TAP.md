# Tích hợp thông báo sau khi lưu bài tập

Ngày kiểm chứng: 2026-12-05. Phần tích hợp của Ngọc đã sẵn sàng để Thắng gọi khi module tạo bài tập hoàn thành. Chưa tạo Service/Controller/View bài tập thay Thắng và chưa tự phát thông báo từ dữ liệu seed.

**Cập nhật 2026-12-06:** DI có hai subscriber StudentNotifier/DeadlineReminderObserver; subscriber nhắc dùng scope riêng, lập lịch SQL qua Service, worker dùng cùng Service để xử lý đúng giờ/phục hồi và đổi hạn (tài liệu14). Mốc302 test thuộc lần refactor kiến trúc,203 thuộc lần làm helper; kết quả/hướng dẫn mới xem tài liệu17. Không đổi chữ ký hàm tích hợp cho Thắng; việc ghép và nghiệm thu toàn nhóm để sau theo yêu cầu người dùng.

## 1. Hàm bàn giao cho Thắng

Inject `IAssignmentNotificationService`, rồi gọi **sau khi bài tập đã lưu, commit và dispose giao dịch**:

```csharp
var dispatch = await assignmentNotifications.PublishCreatedAsync(
    actorUserId: teacherUserId,
    assignmentId: savedAssignmentId,
    cancellationToken);
```

`teacherUserId` lấy từ tài khoản đã xác thực phía server. `savedAssignmentId` là ID bài tập vừa lưu thành công. Hàm chỉ nhận hai ID; không nhận tiêu đề, hạn nộp, lớp hoặc danh sách người nhận từ form. Service tự đọc chúng từ database.

- Người gọi phải có role hiện tại `TEACHER` và được phân công lớp chứa bài tập. Student, người dùng thiếu/sai role, giảng viên khác hoặc lớp chưa phân công bị từ chối.
- Không gọi khi DbContext còn thay đổi chưa lưu, transaction EF đang mở hoặc ambient transaction. Có `CommitRequired` để tránh phát thông báo cho lần lưu chưa hoàn tất.
- Kết quả thông báo độc lập với việc lưu bài tập: nếu thông báo lỗi/hủy, không tạo lại hoặc tuyên bố bài tập chưa được lưu. Ghi log kết quả và thử lại bằng cùng `assignmentId` khi phù hợp.
- `Program.cs` đã đăng ký Repository/Service scoped, Publisher với StudentNotifier và DeadlineReminderObserver, sink SQL và cấu hình offset. Helper dùng DI cùng scope của request; subscriber nhắc tự tạo scope mới. Không giữ DbContext hoặc Service scoped trong singleton.

## 2. Luồng thực hiện

```text
Bài tập đã commit/dispose
 → PublishCreatedAsync(teacherUserId, assignmentId)
 → đọc lại role, lớp phụ trách và bài tập trong SQL
 → tìm sự kiện theo AssignmentId
 → nếu chưa có: chốt tiêu đề/hạn/người nhận, lưu sự kiện + người nhận cùng giao dịch
 → kết thúc giao dịch chuẩn bị
 → AssignmentPublisher → StudentNotifier → sink SQL → hộp thư sinh viên
 → tất cả subscriber thành công: ghi PublishedAt
```

Giao dịch chuẩn bị dùng RepeatableRead để giữ các dữ liệu đã đọc cho tới khi chốt sự kiện. Chỉ sau khi scope này đã commit/dispose mới gọi Publisher, tương thích với yêu cầu của sink SQL. Snapshot và các dòng người nhận cùng commit hoặc rollback; không ghi một phần danh sách.

Người nhận là User role đúng `STUDENT` và Enrollment.Status đúng `Active`, so sánh ordinal, loại trùng và sắp ổn định. Chỉ chốt danh sách trong lần chuẩn bị đầu tiên. Người ghi danh thêm sau đó không được đưa vào thông báo tạo bài tập cũ khi retry. Danh sách rỗng được phép: sự kiện vẫn hoàn tất với RecipientCount = 0.

## 3. Mã sự kiện và nội dung bền vững

Hai bảng mới, không sửa Entity Assignment của Thắng:

| Bảng | Nội dung |
|---|---|
| `assignment_notification_events` | EventId GUID PK; AssignmentId int unique/FK; ClassRoomId FK; Title ≤500; CreatedAt, DueAt UTC; PublishedAt nullable |
| `assignment_notification_recipients` | PK `(EventId, StudentId)`, FK đến sự kiện và User; lưu danh sách người nhận đã chốt |

- Unique AssignmentId bảo đảm một sự kiện **tạo bài tập** cho mỗi bài tập. EventId được sinh một lần, lưu SQL, giữ nguyên qua request mới và khởi động lại tiến trình.
- Gọi đồng thời dùng cùng sự kiện đã được SQL chấp nhận. Chỉ thử lại khâu chuẩn bị tối đa một lần khi đụng unique key/deadlock; không tự tạo lại bài tập hoặc lặp vô hạn.
- Retry dùng nguyên Title, DueAt và danh sách người nhận đã chốt, kể cả khi tiêu đề/hạn/ghi danh đã đổi. Đây là thông báo tạo bài tập ban đầu; thông báo sửa bài/đổi hạn cần nghiệp vụ riêng.
- Nếu bài tập bị chuyển sang lớp khác sau khi đã có sự kiện, trả `SourceChanged`, không tự đổi lớp/người nhận của sự kiện cũ.
- Sink SQL vẫn chống trùng EventId/Kind/StudentId. Lần gửi lỗi một phần không xóa các thông báo đã thành công. Gọi lại sẽ bổ sung mục còn thiếu và giữ nguyên ReadAt/CreatedAt của các mục cũ.
- PublishedAt chỉ được ghi khi mọi subscriber hoàn tất. Gọi lại sự kiện đã hoàn tất trả AlreadyPublished và không phát lại; PublishedAt đầu tiên không bị đổi.
- Hủy sau khi đã chốt sự kiện được truyền ra caller; bản ghi sự kiện còn trong SQL để gọi lại. Nếu lỗi lưu dấu hoàn tất sau khi đã gửi, retry cũng không tạo trùng các thông báo đã lưu.

`CreatedAt` ở bảng sự kiện là thời điểm chuẩn bị sự kiện lần đầu; Assignment hiện chưa có trường thời điểm tạo. `RecipientCount` là số người nhận trong snapshot, không phải số thông báo mới được thêm hoặc số người đã đọc.

## 4. Hợp đồng thời gian

`Assignment.Deadline` là SQL `datetime2`, không mang offset và không giữ DateTime.Kind. Cấu hình hiện tại diễn giải giá trị này là **giờ Việt Nam UTC+7**, thống nhất phần hiển thị hộp thư:

```json
"Notifications": {
  "AssignmentCreated": {
    "DeadlineUtcOffset": "07:00:00"
  }
}
```

Ví dụ Deadline `20/12/2026 23:59` được chuyển thành DueAt `20/12/2026 16:59 UTC`. Không dùng múi giờ Windows hoặc `DateTime.ToUniversalTime()` để suy đoán. Offset cấu hình phải là số phút nguyên trong khoảng UTC-14 đến UTC+14, được kiểm tra khi khởi động.

Đây là hợp đồng triển khai hiện tại, chưa phải tuyên bố đã trao đổi với Thắng. Khi ghép code, Thắng cần lưu Deadline theo giờ Việt Nam; nếu module nguồn chọn lưu UTC trong datetime2 thì thống nhất đổi offset thành `00:00:00` cho các sự kiện mới. Không tự chuyển lại các snapshot đã lưu.

Hạn nộp phải còn trong tương lai khi tạo sự kiện. Bài tập đã quá hạn trả `Expired` và không chuẩn bị sự kiện mới. Với sự kiện đang dở, kiểm tra lại hạn snapshot trước mỗi lần publish; nếu đã tới hạn thì không bắt đầu phát mới. Sự kiện đã hoàn tất vẫn trả AlreadyPublished dù hạn đã qua.

## 5. Kết quả để module nguồn xử lý

`AssignmentNotificationDispatchResult` gồm Code, EventId nullable, RecipientCount và AlreadyPublished.

| Code | Ý nghĩa |
|---|---|
| `Success` | Mọi subscriber hoàn tất, hoặc sự kiện đã hoàn tất từ trước |
| `Forbidden` | Không phải Teacher hiện tại hoặc không phụ trách lớp |
| `NotFound` | Không tìm thấy bài tập đã lưu |
| `InvalidData` | ID/tiêu đề/ngày hoặc offset không hợp lệ; tiêu đề sau trim tối đa 500 |
| `CommitRequired` | Còn pending changes hoặc transaction nguồn chưa kết thúc |
| `SourceChanged` | Bài tập đã chuyển lớp sau khi chốt sự kiện |
| `Expired` | Đã tới/quá hạn trước khi bắt đầu phát |
| `DeliveryFailed` | Có subscriber lỗi; giữ sự kiện để gọi lại, các thông báo đã thành công vẫn còn |
| `StorageUnavailable` | Không hoàn tất thao tác SQL; không coi là gửi thành công |

CancellationToken bị hủy được truyền thành OperationCanceledException. Nếu một người nhận trong snapshot đã rút lớp/đổi role trước khi được lưu thông báo mới, sink hiện tại vẫn từ chối người đó và có thể trả DeliveryFailed cho lượt phát; chưa tự bỏ người nhận khỏi snapshot hoặc giả thành đã hoàn tất.

## 6. Schema và kiểm thử

Database SIMS đã tồn tại cần chạy:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -d SIMS -b -f 65001 -i tools/sql/CreateAssignmentNotificationEvents.sql
dotnet build SIMS.slnx
dotnet test SIMS.slnx
```

Script chỉ thêm hai bảng/index/FK/check nếu chưa có, chạy lại giữ dữ liệu. `EnsureCreated()` không cập nhật database cũ. Trên SIMS local đã áp dụng; bài tập mẫu hiện có hạn trong tháng12/2026 nhưng không tự phát nguồn/thông báo. Đổi ngày không tự thay thế lời gọi helper sau commit.

Kết quả đã kiểm chứng:

- Build .NET 11 thành công, 0 cảnh báo/lỗi; **203/203 test toàn solution qua**, không skip, gồm 173 ca trước và **30 ca tích hợp mới**.
- 30 ca mới đều dùng SQL Server riêng: nội dung/roster từ SQL, quyền, pending/EF/ambient transaction, quá hạn/tiêu đề/ngày sai, offset 0/+7/-5, 6 lượt gọi đồng thời, lưu sự kiện/người nhận atomic, retry sau lỗi/hủy, giữ ReadAt, không thêm người ghi danh muộn, không chuyển lớp snapshot và script schema chạy lại giữ dữ liệu.
- Có test đi qua helper → Publisher → sink SQL → HTTP đăng nhập cookie thật → hộp thư → đánh dấu đã đọc → gọi lại helper không reset trạng thái.
- Tổng hiện tại: 121 ca không phụ thuộc SQL, 82 ca SQL. Không cộng các runner demo có ca dùng chung.
- Ứng dụng chính khởi động với cấu hình/DI mới ở localhost:5053. Bài tập/điểm danh và dữ liệu hộp thư hiện có giữ nguyên; các database test tự dọn.

```powershell
dotnet test SIMS.slnx --filter "FullyQualifiedName~AssignmentNotificationIntegrationTests"
```

## 7. Phần vẫn chờ module nguồn

Chưa có màn hình/Service tạo bài tập của Thắng nên chưa có lời gọi tự động từ thao tác tạo bài tập thật. Thắng cần ghép lời gọi ở mục 1 và nghiệm thu toàn luồng qua giao diện.

Sự kiện được lưu sau khi helper được gọi, không nằm trong cùng transaction tạo bài tập. Nếu ứng dụng dừng giữa commit bài tập và lần gọi helper đầu tiên, hiện chưa có cơ chế tự phát hiện và bù sự kiện. Chưa có retry nền cho thông báo tạo bài tập mới, outbox nguyên tử cùng bài tập hoặc email/push. Worker nhắc hạn 24 giờ/2 giờ và đối chiếu đổi hạn đã có ở tài liệu 14; worker chỉ nhận nguồn đã được helper ghi nhận. Chưa commit/push.
