# Nhắc hạn nộp bài trước 24 giờ và 2 giờ

Mốc refactor kiến trúc: 2026-12-06. Quy tắc do người dùng chọn: **hai lần nhắc, trước hạn 24 giờ và trước hạn 2 giờ**. Đã có lịch SQL, tác vụ nền và nhãn riêng trong hộp thư Student. Nghiệp vụ chuyển từ Repository sang Service; ứng dụng đăng ký StudentNotifier/DeadlineReminderObserver. **302/302 test** là kết quả của mốc refactor; kết quả/hướng dẫn chung hiện hành ở [tài liệu17](17_HUONG_DAN_KIEM_THU_CHUNG.md).

## 1. Quy tắc gửi

| Mốc | Khi nào được gửi | Nhãn trong hộp thư |
|---|---|---|
| 24 giờ | Từ hạn −24 giờ đến trước hạn −2 giờ | Nhắc trước 24 giờ |
| 2 giờ | Từ hạn −2 giờ đến trước hạn nộp | Nhắc trước 2 giờ |

- Mỗi mốc có mã riêng. Một sinh viên nhận tối đa một thông báo cho mỗi mốc của cùng sự kiện nguồn/hạn nộp, kể cả khi nhiều instance chạy đồng thời hoặc ứng dụng khởi động lại. Thông báo bài tập mới là thông báo riêng.
- Nếu bài tập được ghi nhận sau thời điểm của một mốc, bỏ qua mốc đã qua. Ví dụ bài tập còn 12 giờ: bỏ mốc 24 giờ, vẫn nhắc trước 2 giờ; còn 1 giờ: không gửi bù hai mốc. Hiện CreatedAt nguồn là lúc helper ghi nhận sự kiện lần đầu, vì Assignment chưa có trường thời điểm tạo.
- Nếu ứng dụng dừng qua mốc 24 giờ và chạy lại khi còn 1 giờ, chỉ gửi mốc 2 giờ. Nếu đã quá hạn, không gửi. Không gửi dồn hai lời nhắc khi khôi phục.
- Người nhận là các User có role đúng `STUDENT`, Enrollment.Status đúng `Active` **tại thời điểm xử lý mốc**. Sinh viên ghi danh sau thông báo tạo bài tập vẫn nhận mốc tương lai; sinh viên đã rút lớp/đổi role bị loại. Chưa có quy tắc loại người đã nộp bài; hiện áp dụng cho mọi Student Active.
- Mốc không có người nhận vẫn hoàn tất. Người ghi danh thêm sau đó chỉ nhận các mốc chưa hoàn tất.
- Deadline datetime2 được hiểu theo cấu hình UTC+7 dùng chung với helper tạo thông báo; lịch/thông báo lưu UTC. Hộp thư hiển thị giờ Việt Nam.

Ví dụ hạn **20/12/2026 lúc 23:59**: nhắc lần 1 lúc **19/12/2026 23:59**, lần 2 lúc **20/12/2026 21:59**, theo giờ Việt Nam.

## 2. Luồng tích hợp và phạm vi

```text
Thắng lưu bài tập → commit/dispose
 → IAssignmentNotificationService.PublishCreatedAsync(teacherUserId, assignmentId)
 → sự kiện nguồn lưu SQL (tài liệu 13)
 → AssignmentPublisher gọi hai subscriber:
     StudentNotifier → thông báo bài tập mới
     DeadlineReminderObserver → scope riêng → DeadlineReminderService → đối chiếu/lưu hai lịch SQL
 → worker tiếp tục gọi cùng Service mỗi chu kỳ
 → khi tới giờ: thông báo hộp thư + dấu Sent cùng giao dịch SQL
```

Không cần Thắng gọi thêm hàm lập lịch riêng. Subscriber đối chiếu toàn bộ sự kiện nguồn đã commit qua Service, đọc lại bài tập hiện tại từ SQL; không tin payload sự kiện để tự tạo nguồn mới. Worker dùng cùng đường xử lý để phục hồi sau lỗi subscriber hoặc thay đổi hạn. Cả hai chỉ nhận bài tập đã có sự kiện nguồn từ helper, không tự tạo sự kiện/thông báo cho bài tập seed. StudentNotifier lỗi không chặn DeadlineReminderObserver; lỗi subscriber được Publisher gom lại và helper trả DeliveryFailed. Nếu subscriber nhắc lỗi, worker vẫn có thể phục hồi từ sự kiện đã commit mà không cần caller phát lại. Worker này không phát lại thông báo bài tập mới.

### Trách nhiệm theo tầng

- `DeadlineReminderService`: hai mốc/cửa sổ gửi, múi giờ theo cấu hình, tạo/khôi phục/hủy/bỏ qua lịch, xử lý đổi hạn/nguồn, lọc đúng role STUDENT và ghi danh Active, chống trùng người nhận, giới hạn số lịch mỗi chu kỳ, tạo nội dung và đánh dấu Sent. Không dùng DbContext hoặc EF Core.
- `IDeadlineReminderRepository` / `DeadlineReminderRepository`: truy vấn nguồn, lịch và ứng viên nhận theo lớp; đưa entity mới vào unit of work; mở giao dịch Serializable và giữ khóa SQL. Trả về role/trạng thái thực, Service quyết định ai được nhận. Không chứa quy tắc 24 giờ/2 giờ hoặc chuyển trạng thái lịch.
- `IDeadlineReminderTransaction` / `DeadlineReminderTransaction`: SaveChanges + commit cả lịch/thông báo, rollback khi lỗi/hủy, nhả khóa và dọn tracking của riêng lịch/thông báo kể cả sau commit; giữ tracking của module khác.
- `DeadlineReminderObserver`: subscriber SQL thực tế trong DI, tạo scope mới để gọi Service sau khi helper chốt sự kiện. Không dùng scheduler trong bộ nhớ cho ứng dụng chính.
- `DeadlineReminderWorker`: timer, scope mới mỗi chu kỳ, log và thử lại; không chứa quy tắc nghiệp vụ. Khóa bận thì bỏ qua lần đó, chu kỳ sau đối chiếu lại từ nguồn SQL.

`DeadlineReminderScheduler` trong `Patterns/Observer` vẫn dành cho demo/test bộ nhớ cũ, không được đăng ký trong ứng dụng chính. Subscriber mới và worker cùng dùng lịch SQL nên không có hai bộ lịch song song.

Ứng dụng phải đang chạy để xử lý tác vụ nền; khi chạy lại sẽ đọc SQL và áp dụng cửa sổ gửi ở mục 1. Đây là thông báo trong ứng dụng, chưa có email/push và chưa có tiến trình chạy độc lập khi web app đã dừng.

## 3. Lưu trữ, tính nguyên tử và thử lại

- Entity `AssignmentDeadlineReminder`, bảng `assignment_deadline_reminders`: ReminderId GUID PK; SourceEventId, AssignmentId, ClassRoomId; Kind; DueAt, NotifyAt; Status và CompletedAt. Unique `(SourceEventId, DueAt, Kind)`; index `(Status, NotifyAt)`; check loại, trạng thái và thời điểm nhắc.
- Hai loại mới `DeadlineReminder24Hours`, `DeadlineReminder2Hours`. Giữ `DeadlineReminder` để đọc dữ liệu/demo cũ. `student_notifications` giữ unique `(EventId, Kind, StudentId)`; EventId lời nhắc lấy từ ReminderId.
- Repository dùng giao dịch Serializable và `sp_getapplock` theo database, chủ sở hữu Transaction. Worker khác đang giữ khóa thì bỏ qua chu kỳ; khóa tự nhả khi commit, rollback hoặc mất kết nối.
- Đọc deadline/nội dung/roster, đối chiếu lịch, thêm thông báo và đánh dấu Sent trong cùng giao dịch. Lỗi/hủy trước commit rollback cả chu kỳ; không để một phần sinh viên đã có thông báo còn lịch lại chưa hoàn tất. Khi commit đã thành công thì lần chạy sau thấy Sent và không tạo lại, giữ nguyên ReadAt/CreatedAt.
- Worker và subscriber tạo scope/DbContext mới, không giữ tracking của lần lỗi. Tối đa 100 lịch được gửi mỗi chu kỳ theo mặc định; lịch còn lại giữ Pending. Service lọc nguồn/người nhận và đưa thông báo vào Repository; transaction lưu cả thông báo và lịch. Không gọi sink bài tập mới vốn yêu cầu không có giao dịch.
- Bảng lịch cố ý không FK đến nguồn để giữ lịch sử và hủy lịch mồ côi. Các FK hiện có của bài tập/thông báo vẫn được giữ; tài liệu này không thêm chức năng xóa bài tập hoặc thay quy tắc xóa của module nguồn.

## 4. Đổi hạn, đổi lớp hoặc mất nguồn

- Mỗi chu kỳ đọc Deadline và Title hiện tại từ Assignment. Đổi hạn: hủy lịch Pending của hạn cũ, tạo hai lịch theo hạn mới. Lời nhắc chưa gửi dùng tiêu đề hiện tại, còn thông báo đã gửi giữ nội dung lịch sử.
- Nếu hạn thay đổi làm một cửa sổ đã qua, bỏ qua mốc đó theo mục 1. Nếu đổi trở lại hạn cũ, lịch đã Sent không gửi lại; lịch Cancelled chưa gửi có thể mở lại nếu còn phù hợp.
- Bài tập chuyển sang lớp khác với sự kiện nguồn, nội dung không hợp lệ hoặc mất nguồn: hủy lịch Pending, không gửi cho lớp cũ. Việc thông báo cho lớp mới cần hợp đồng nghiệp vụ mới; helper hiện trả SourceChanged.
- Nếu bài tập đã quá hạn, hủy lịch Pending và không gửi. Thông báo đã gửi không bị xóa.

## 5. Chạy trên database đã tồn tại

`EnsureCreated()` không nâng cấp schema cũ. Sau các script điểm danh/thông báo trước đó, chạy:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -d SIMS -b -f 65001 -i tools/sql/CreateAssignmentDeadlineReminders.sql
dotnet build SIMS.slnx
dotnet test SIMS.slnx
dotnet run --project SIMS/SIMS.csproj --launch-profile http
```

Script có thể chạy lại: tạo bảng/index/check nếu chưa có và cập nhật check loại thông báo để nhận hai mốc mới; không sửa các bản ghi nghiệp vụ, ReadAt hoặc thông báo cũ. Cấu hình trong appsettings.json:

```json
"Notifications": {
  "AssignmentCreated": { "DeadlineUtcOffset": "07:00:00" },
  "DeadlineReminders": {
    "PollInterval": "00:00:30",
    "MaxDeliveriesPerCycle": 100
  }
}
```

Program đăng ký Repository/Service scoped và DeadlineReminderWorker hosted service. PollInterval hợp lệ 5 giây–5 phút; batch 1–500 lịch. Worker kiểm tra ngay khi khởi động rồi nghỉ giữa các chu kỳ: thời điểm xuất hiện thông báo có thể trễ khoảng một chu kỳ cộng thời gian xử lý/tồn đọng, không phải timer chính xác từng giây.

Phiên bản hiện tại quét các sự kiện nguồn và lịch đã lưu mỗi chu kỳ. Nếu triển khai với dữ liệu lớn cần bổ sung phân trang đối chiếu/retention thay vì xem batch gửi là giới hạn toàn bộ chi phí quét.

## 6. Kiểm chứng

- **2026-12-06: 302/302 test solution Release đạt**, không fail/skip: 159 SQL và 143 không phụ thuộc SQL. Thêm 21 unit test Service và 3 SQL test Observer so với mốc QA 278; compile không lỗi/cảnh báo. Kết quả `%TEMP%/sims-deadline-architecture-20261206/deadline-architecture.trx`. 63 kiểm tra Chrome thuộc mốc QA trước, không chạy lại trong refactor không đổi UI này.
- 21 unit test mới kiểm tra nghiệp vụ không phụ thuộc SQL: cửa sổ gửi/biên giờ, bài tạo gần hạn, lọc role/trạng thái ordinal và trùng ID, đổi/khôi phục hạn, nguồn sai/mất/hết hạn, roster rỗng, batch, khóa bận, dispose khi lỗi và cấu hình batch sai.
- 3 SQL test mới đi qua helper + Publisher + hai subscriber: lưu lịch ngay khi publish và xử lý đủ hai mốc bằng scope mới không trùng; notifier lỗi không chặn lịch; subscriber lịch lỗi do constraint thì rollback, worker phục hồi từ nguồn đã commit và publish lại không trùng. Không gọi worker nền theo thời gian thật trong các ca này; gọi cùng Service mà worker sử dụng với đồng hồ điều khiển.
- Mốc lịch sử khi làm worker: **232/232 test đạt**, 203 ca trước +29 ca mới; 122 ca không phụ thuộc SQL và 110 ca SQL.
- 28 ca SQL mới: đúng biên 24 giờ/2 giờ, trước biên không gửi, chạy lại giữ trạng thái đã đọc, bắt kịp sau downtime, bài tạo gần hạn, gia hạn/rút ngắn/khôi phục hạn, tiêu đề/roster hiện tại, role có trailing space, roster rỗng, worker đồng thời, giới hạn batch, SQL lỗi rollback, hủy giữa lúc lưu, nguồn thiếu/chuyển lớp/hết hạn, múi giờ cấu hình và script nâng cấp từ check cũ giữ dữ liệu.
- Có HTTP đăng nhập bằng cookie thật → hộp thư hiện đủ hai nhãn → đánh dấu tất cả đã đọc. Một unit test kiểm tra worker tiếp tục sau lỗi tạm thời, dùng scope mới và dừng sạch.
- Kiểm thử dùng database ngẫu nhiên riêng, tự dọn; không tạo bài tập/thông báo giả trong SIMS thật.

```powershell
dotnet test SIMS.slnx -c Release --no-restore --filter "FullyQualifiedName~DeadlineReminderServiceTests|FullyQualifiedName~DeadlineReminderObserverIntegrationTests|FullyQualifiedName~DeadlineReminderIntegrationTests|FullyQualifiedName~DeadlineReminderWorkerTests"
```

## 7. Còn lại khi ghép module

Thắng vẫn cần ghép helper sau khi lưu bài tập và nghiệm thu qua màn hình thật. Khoảng trống giữa commit bài tập và lần gọi helper đầu tiên chưa có outbox nguyên tử hoặc cơ chế bù; worker không thể tự phát hiện bài tập chưa có sự kiện nguồn. Chưa có retry nền cho thông báo tạo bài tập mới, email/push hay quy tắc bỏ người đã nộp bài. Chưa commit/push.
