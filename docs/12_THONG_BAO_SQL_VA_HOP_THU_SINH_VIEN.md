# Thông báo SQL Server và hộp thư sinh viên

Ngày kiểm chứng ban đầu: 2026-12-05. Tài liệu mô tả sink SQL và hộp thư Student. Hiện đã có helper sau commit (tài liệu13), Observer SQL/worker nhắc24h/2h (tài liệu14), thông báo thủ công Teacher/Admin và hộp thư chung (tài liệu15), hướng dẫn/helper test chung (tài liệu17). Các số173/232 bên dưới là mốc lịch sử, không phải tổng hiện tại. Ghép nguồn bài tập của Thắng được để sau theo yêu cầu người dùng.

## 1. Thành phần và luồng

```text
AssignmentPublisher → StudentNotifier → IAssignmentNotificationSink
                                      └─ SqlAssignmentNotificationSink
                                         → IStudentNotificationRepository → SQL Server

NotificationsController → IStudentNotificationService
                        → IStudentNotificationRepository → SQL Server
```

- `Services/SqlAssignmentNotificationSink.cs` là sink của ứng dụng chính; bản `InMemoryAssignmentNotificationSink` giữ cho demo/test lõi. Tách sink SQL khỏi thư mục Observer để các runner .NET 10 chỉ liên kết lõi vẫn chạy độc lập.
- `StudentNotificationRepository` chỉ đọc/ghi EF Core. Sink kiểm tra nội dung/người nhận; Service hộp thư kiểm tra vai trò hiện tại, Controller lấy UserId từ cookie và ánh xạ kết quả HTTP.
- `Program.cs` đăng ký Repository, Service, sink, StudentNotifier và AssignmentPublisher theo scoped, TimeProvider.System singleton. Không đưa DbContext/sink scoped vào singleton hoặc tự chạy Scheduler bộ nhớ trong host chính.
- Đã kiểm chứng gọi Publisher bằng test: ba sinh viên nhận ba thông báo SQL, publish lại cùng EventId không tăng số bản ghi. Đây là lời gọi test, chưa phải sự kiện phát tự động từ module bài tập.

## 2. Bảng `student_notifications`

| Cột | Kiểu SQL | Ý nghĩa |
|---|---|---|
| `NotificationId` | bigint identity | Khóa của một thông báo |
| `EventId` | uniqueidentifier | Giữ nguyên khi thử lại cùng sự kiện |
| `AssignmentId` / `ClassRoomId` / `StudentId` | int | Khóa ngoại tới bài tập, lớp và User nhận |
| `Kind` | nvarchar(32) | `AssignmentCreated` hoặc `DeadlineReminder` |
| `Title` | nvarchar(500) | Chụp tiêu đề lúc thông báo được tạo, không tự cập nhật theo bài tập |
| `DueAt` | datetimeoffset(7) | Thời hạn có múi giờ rõ ràng, lưu UTC |
| `CreatedAt` | datetimeoffset(7) | Thời điểm sink lưu thông báo lần đầu, không phải thời điểm sinh viên đọc |
| `ReadAt` | datetimeoffset(7), nullable | Null khi chưa đọc; giữ thời điểm đọc đầu tiên |

Unique index `(EventId, Kind, StudentId)` chống trùng trên database, kể cả hai request lưu cùng lúc. Check constraint giới hạn đúng hai Kind. Có index theo người nhận/thời điểm và người nhận/ReadAt; các khóa ngoại hạn chế xóa cha khi còn thông báo, nhất quán cách cấu hình hiện tại của nhóm.

Sink yêu cầu EventId khác rỗng, khóa dương, Kind hợp lệ, Title không trắng và tối đa 500 ký tự. Với thông báo mới, bài tập phải thuộc đúng lớp, người nhận có role hiện tại `STUDENT` và ghi danh đúng `Active` (so sánh ordinal). Không lấy người nhận từ form phía sinh viên.

Gửi lại cùng khóa/cùng nội dung không thêm dòng, không reset CreatedAt hoặc ReadAt. Khóa cũ có nội dung khác bị từ chối thay vì ghi đè. Replay đúng nội dung của thông báo đã lưu vẫn thành công sau khi người nhận rút lớp; lịch sử không bị xóa. Hai request đụng unique key được đối chiếu lại nội dung sau khi SQL quyết định bản ghi thắng.

Sink chỉ lưu sau khi giao dịch bài tập đã commit và được dispose. `InsertOrGetAsync` từ chối khi DbContext còn giao dịch đang mở. Không tự retry toàn bộ bài tập hoặc báo bài tập chưa lưu khi publish lỗi sau commit; cơ chế outbox/retry sự kiện sẽ được lựa chọn lúc tích hợp bước 3.

## 3. Hộp thư sinh viên

Đăng nhập bằng tài khoản Student → menu **Thông báo**, hoặc `/Notifications`.

- Hai bộ lọc **Tất cả** / **Chưa đọc** có số lượng riêng cho đúng người đăng nhập.
- Danh sách xếp mới nhất trước, phân trang 20 mục, thứ tự ổn định theo CreatedAt rồi NotificationId. Trang vượt giới hạn được đưa về trang cuối hợp lệ.
- Thẻ hiển thị loại, tiêu đề, lớp, hạn nộp, thời điểm nhận và trạng thái đã đọc. Thời gian hiển thị theo giờ Việt Nam, dữ liệu lưu UTC.
- Có POST đánh dấu một mục hoặc toàn bộ thông báo còn chưa đọc. GET không thay đổi dữ liệu; mọi POST yêu cầu anti-forgery và theo POST → Redirect → GET.
- ID người nhận do Controller lấy từ claim; gửi `StudentId` hoặc `actorUserId` giả trong form không đổi được người thực hiện. Thông báo ngoài quyền và ID không tồn tại cùng trả 404, không lộ chủ sở hữu.
- Service đọc lại role trong database, nên cookie Student cũ không đủ quyền nếu tài khoản đã đổi role. Câu lệnh cập nhật còn lọc đúng người nhận và role hiện tại; marking lại không thay ReadAt đầu tiên.
- Lỗi lưu trữ được log/đổi thành 503 phù hợp, không giả thành danh sách rỗng. Hủy thao tác được truyền ra ngoài. Tiêu đề được Razor encode, không render nội dung thành HTML.
- Giao diện bám prototype: thẻ trắng, viền xanh cho mục mới, icon chuông/đồng hồ, nhãn trạng thái; hỗ trợ focus, nút từ 44px, bố cục mobile và trạng thái đang gửi. Không có nút xem bài tập giả khi module nguồn chưa tích hợp.

## 4. Cập nhật database hiện có

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -d SIMS -b -f 65001 -i tools/sql/CreateStudentNotifications.sql
dotnet run --project SIMS/SIMS.csproj --no-build --launch-profile http
```

`EnsureCreated()` không thêm bảng vào database đã có. Script tạo bảng/index/FK nếu chưa có, chạy lại không ghi đè dữ liệu và dừng khi phát hiện một số sai lệch schema hiện có. Không thay quy trình chung bằng migrations, không xóa database hoặc tự seed thông báo demo.

Đã áp dụng vào SIMS local: User vẫn 15, Attendance vẫn 15, checksum các trường điểm danh cũ vẫn 45. Bảng thông báo mới hiện **0 bản ghi**. Vì chưa gắn Publisher vào luồng tạo bài tập, hộp thư thật trống là trạng thái đúng, không phải lỗi lưu thông báo.

Tài khoản seed để mở màn hình: `an@sims.edu` / `123456`. Host local: `http://localhost:5053/Notifications`.

## 5. Kiểm thử và bằng chứng

| Bộ kiểm tra | Kết quả |
|---|---|
| Build .NET 11 | Thành công, 0 cảnh báo/lỗi |
| Toàn bộ `SIMS.Tests` | **173/173 qua**, không skip; 144 ca trước + 29 ca mới |
| 18 test SQL thông báo | Lưu/đọc qua context mới, giữ ReadAt/CreatedAt khi replay/rút lớp, 6 yêu cầu đồng thời cùng khóa, xung đột nội dung, Kind/người nhận độc lập, role/Active/lớp/payload, phân trang/thứ tự/đếm riêng, quyền mark, lỗi kết nối/hủy, Publisher, check/FK và script schema chạy lại giữ dữ liệu |
| 11 test HTTP thông báo | Login cookie thật, chỉ xem dữ liệu riêng, encode title, đánh dấu/đọc lại qua client mới, giả StudentId bị bỏ qua, chống truy cập chéo, bulk đúng người, anti-forgery/GET không ghi, Admin/Teacher/anonymous/cookie role cũ, bộ lọc sai |
| Chrome | **16 kiểm tra qua**: login Student thật, menu/hộp thư rỗng/lọc chưa đọc trên host chính; ảnh MVC có dữ liệu từ host SQL test riêng, thẻ chưa đọc/đã đọc, encode và loading; hai trạng thái vừa màn hình ở 320/375/414/768px, nút ít nhất 44px |
| Đối chiếu dữ liệu thật | Không tạo thông báo giả trong SIMS; các database test riêng tự dọn |

Các test mới đều dùng SQL Server, nên tổng hiện tại gồm **121 ca không phụ thuộc SQL và 52 ca SQL**. Không cộng lại các bộ demo có ca dùng chung. Đã xem ảnh desktop/mobile, chưa thử điện thoại vật lý. Chrome kiểm tra trạng thái có dữ liệu bằng snapshot HTML nguyên bản của MVC/SQL test, chỉ nạp asset từ host chính, không gửi form snapshot vào SIMS; hiệu ứng ghi/đọc đã kiểm tra bằng HTTP và SQL thật.

```powershell
dotnet test SIMS.slnx
dotnet test SIMS.slnx --filter "FullyQualifiedName~StudentNotificationSqlServerTests|FullyQualifiedName~NotificationsControllerHttpTests"

# Xuất hai trạng thái HTML từ SQL/HTTP test ra thư mục Temp để kiểm tra giao diện
$env:SIMS_NOTIFICATION_UI_SNAPSHOT = Join-Path $env:TEMP 'sims-notifications-review'
dotnet test SIMS.slnx --filter "FullyQualifiedName~RealCookieLogin_ShowsOnlyOwnNotificationsAndEncodesTitle|FullyQualifiedName~MarkRead_UsesAuthenticatedStudent_AndPersistsAfterReload"
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Test-NotificationsBrowser.ps1 -SnapshotDirectory $env:SIMS_NOTIFICATION_UI_SNAPSHOT
```

Snapshot mặc định nạp asset tại localhost:5053; cần SIMS đang chạy để kiểm tra Chrome. Script dùng profile tạm riêng, xuất ảnh và đóng đúng Chrome do nó mở. Không đưa profile/cookie/snapshot test vào repo.

## 6. Còn lại ngoài phạm vi bước 1–2

- Ghép `IAssignmentNotificationService.PublishCreatedAsync` **sau commit/dispose** vào module tạo bài tập của Thắng; helper đã tự lưu EventId, roster và chuyển Deadline theo cấu hình UTC+7, xem tài liệu 13.
- Đã có lịch SQL, subscriber và worker hai mốc, xử lý đổi hạn/nguồn mất/chuyển lớp; lịch RAM chỉ dành cho demo. Email/push ngoài phạm vi hiện tại.
- Đã có màn Teacher gửi thông báo lớp và Admin gửi/thu hồi theo phạm vi, cùng danh sách đã gửi. Hộp thư nhận hiện dành cho Student; không có inbox nhận riêng cho Teacher/Admin trong bảy màn đã chốt. Chỉ chuẩn bị commit trong lượt bàn giao, không push.
