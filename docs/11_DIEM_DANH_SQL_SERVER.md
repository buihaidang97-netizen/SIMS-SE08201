# Điểm danh tích hợp SQL Server

Ngày kiểm chứng: 2026-12-05. Khi kiểm chứng nhóm dùng .NET 11 / EF Core 11. **Từ 2026-12-06 toàn solution đã thống nhất .NET 10 / EF Core 10 và chuyển sang EF Migrations**; các kết quả .NET 11 bên dưới là lịch sử.

## 1. Luồng đã tích hợp

Giảng viên đăng nhập bằng cookie thật → menu Điểm danh → chọn lớp phụ trách → chọn buổi → gửi đầy đủ P/A/L → SQL Server lưu trong giao dịch → redirect và tải lại kết quả.

- `Program.cs` đăng ký `IAttendanceRepository` / `AttendanceRepository` và `IAttendanceService` / `AttendanceService` theo scoped.
- `Modules/Attendance` chuyển Teacher tới `/Attendance` ở mọi môi trường. Student/Admin vẫn dùng placeholder, chưa có màn hình xem/sửa riêng.
- `/AttendancePreview` vẫn là bản mẫu riêng, chỉ mở ở Development; không dùng làm fallback nếu database lỗi.
- Controller/Service/Razor hiện có được giữ; Repository mới thực hiện đọc/ghi EF Core trên `SimsDbContext` chung.

### Giao diện theo prototype

- `/Attendance` hiển thị bộ lọc lớp và các thẻ buổi học. Mở thẻ vẫn dùng đường dẫn cũ `/Attendance?classRoomId=...&classSessionId=...`, nay là phiếu riêng có nút quay lại danh sách đúng lớp.
- Thẻ hiển thị lớp/môn, ngày, chủ đề, nhãn **Chưa điểm danh / Đã có điểm danh**, số P/L/A đã lưu từ SQL. Thống kê có thể gồm lịch sử của người đã rút lớp, không tuyên bố roster hiện tại đã được điểm danh đầy đủ. Service kiểm tra quyền từng lớp; trang danh sách chưa tải tên sinh viên.
- Phiếu có Sinh viên, Mã SV, radio native dạng pill **Có mặt / Muộn / Vắng** và ghi chú. Nút **Tất cả Có mặt** chỉ đổi lựa chọn, không tự lưu hoặc xóa ghi chú; bộ đếm/cảnh báo chưa lưu cập nhật tại chỗ. Nút hàng loạt chỉ hiện khi JavaScript sẵn sàng; vẫn có thể chọn từng radio và POST khi không có JS.
- Giữ validation đúng dòng, anti-forgery, POST/redirect và cảnh báo khi rời phiếu. Các nút có trạng thái focus/checked/loading; hỗ trợ bàn phím, giảm chuyển động, nút trạng thái cao ít nhất 44px. Ở tablet/điện thoại bảng chuyển thành các khối xếp dọc để Note không quá hẹp.
- Màu/thẻ/bo góc và bố cục bám prototype, nút chính dùng emerald đậm để chữ trắng dễ đọc. Không sửa prototype gốc hoặc thêm schema lịch: chưa hiển thị ca/phòng/LIVE/cửa sổ thời gian chưa có dữ liệu. Số thứ tự buổi suy ra theo ngày/ID trong từng lớp.

## 2. Ánh xạ dữ liệu và chính sách bản đầu

| DTO | Entity / cách ánh xạ |
|---|---|
| `ClassRoomId` | `ClassRoom.ClassId` |
| `TeacherId` | `ClassRoom.TeacherId`; null thành 0, Service từ chối lớp chưa phân công |
| `SubjectName` | Join `Subject.Name` |
| `ClassSessionId` | `ClassSession.SessionId` |
| `SessionDate` | `DateOnly.FromDateTime(ClassSession.Date)`, giữ nguyên ngày, không đổi múi giờ |
| `TimeLabel` | `ClassSession.Topic` làm nhãn buổi |
| `SlotNumber/StartTime/EndTime/Room` | Đã thêm nullable cho ca/giờ/phòng, có check hợp lệ; phần quản lý lịch của Hiếu cần nhập dữ liệu sau |
| `StudentId` | `Enrollment.UserId` / `User.UserId` / `Attendance.UserId` |
| `IsEligible` | So sánh ordinal `Enrollment.Status == "Active"`; Service còn yêu cầu role hiện tại là `STUDENT` |
| Trạng thái chưa điểm danh | Không có Attendance → null; không tự gán Có mặt/Vắng |
| `Note` | `Attendance.Note`, nullable `nvarchar(500)`; tùy chọn cho từng sinh viên/buổi |

Ghi chú không bắt buộc, tối đa 500 ký tự; kiểm tra tại form, Service và kiểu cột SQL. Service đổi chuỗi rỗng/toàn khoảng trắng thành null và trim đầu/cuối các ghi chú khác. Gửi rỗng để xóa ghi chú cũ. Cả trạng thái và ghi chú cùng commit/rollback; ghi chú được Razor encode khi hiển thị, không render thành HTML. Phiếu có textarea ở cuối mỗi dòng; khi màn hình hẹp ô ghi chú chuyển xuống dưới sinh viên/trạng thái. Sửa ghi chú cũng bật cảnh báo thay đổi chưa lưu.

`Active` là chính sách triển khai theo Entity/Seeder mới, chưa phải xác nhận trao đổi ngoài cuộc trò chuyện với Hiếu. Các trạng thái khác, kể cả `active` hoặc `Active `, không đủ điều kiện. Bản đầu dùng ghi danh hiện tại khi đọc/lưu; giữ bản ghi cũ của người đã rút lớp, chưa có roster lịch sử theo ngày buổi học.

## 3. Tính toàn vẹn và lỗi

- `AttendanceService.SaveAsync` mở giao dịch **Serializable trước khi đọc lại** role, quyền phụ trách, lớp/buổi, ghi danh và điểm danh cũ; khóa đọc được giữ tới khi kết thúc giao dịch.
- `UpsertAsync` chỉ chạy trong giao dịch. EF thêm/cập nhật theo cặp buổi/sinh viên, `SaveChangesAsync` chưa commit; không xóa người ngoài danh sách hiện tại.
- `CommitAsync` hoàn tất lần lưu. Dispose khi chưa commit sẽ rollback và xóa các entity đang tracking để tránh lưu lại thay đổi đã hủy.
- Model có unique index `IX_attendances_ClassSessionId_UserId` và check constraint `CK_attendances_Status`. Constraint dùng collation nhị phân và độ dài để giới hạn đúng P/A/L.
- Lỗi SQL/EF dự kiến được log phía server và đổi sang `AttendanceRepositoryException`. Trùng khóa, lỗi ràng buộc, deadlock/xung đột khóa thành `DataConflict`; lỗi kết nối/ghi khác thành kết quả lỗi phù hợp của Service. Không tự retry hoặc ghi đè âm thầm; người dùng tải lại và thử lại. Hủy thao tác được truyền ra ngoài.
- Đã xử lý cả chuỗi `InvalidOperationException → DbUpdateException → SqlException` do SQL execution strategy bọc lỗi. Chỉ mở các wrapper lưu trữ đã biết; lỗi lập trình thuần/cancellation không bị che. Test SQL hồi quy kiểm tra DataConflict/SaveFailed và rollback khi lỗi bọc sâu.
- Các lần lưu đồng thời có thể một bên bị từ chối do xung đột; các yêu cầu thành công vẫn ghi trọn phiếu. Chưa có phiên bản phiếu để phát hiện mọi trường hợp ghi đè từ một tab đã mở lâu.

## 4. Chạy ứng dụng và schema

```powershell
dotnet --version
dotnet build SIMS.slnx
dotnet test SIMS.slnx --no-build
dotnet run --project SIMS/SIMS.csproj --no-build --launch-profile http
```

Ứng dụng chạy tại `http://localhost:5053`. Dữ liệu mẫu phát triển: `teacher@sims.edu` / `123456`; sau lần đổi ngày được người dùng yêu cầu, CLS01 có buổi `02/12/2026`, xem tài liệu15. Các ID là khóa thật, không dùng ID giả10/101 của demo.

Mốc lịch sử khi nối SQL lần đầu: `EnsureCreated()` tạo schema ban đầu và seed 15 bản/bảng nghiệp vụ. Hiện DB đã có thêm các bảng thông báo/lịch, tổng15 bảng; database có sẵn phải dùng script nâng cấp, không tái tạo hoặc seed đè. Hướng dẫn test hiện hành ở tài liệu17.

**Database đã tồn tại từ trước:** `EnsureCreated()` không cập nhật schema. Sau khi đối chiếu dữ liệu, chạy script bổ sung ràng buộc không xóa dữ liệu:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -d SIMS -b -f 65001 -i tools/sql/EnsureAttendanceConstraints.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -d SIMS -b -f 65001 -i tools/sql/AddAttendanceNote.sql
```

Script chạy trong giao dịch, có thể chạy lại; nếu có cặp buổi/sinh viên trùng hoặc trạng thái sai thì dừng để người phụ trách xử lý. Không tự xóa database, gộp bản ghi hay sửa trạng thái. Script bổ sung index/constraint, không thay toàn bộ quy trình schema của nhóm bằng EF migrations.

`AddAttendanceNote.sql` thêm `Note nvarchar(500) NULL` nếu chưa có; không ghi đè dữ liệu nếu chạy lại. Nếu cột Note đã có nhưng sai kiểu/độ dài/nullability thì dừng để kiểm tra, không tự thu hẹp. Database mới tạo từ model đã có cột này. Trên máy hiện tại đã áp dụng script, 15 bản ghi cũ có Note null, số bản ghi và checksum các trường điểm danh cũ giữ nguyên.

## 5. Kiểm thử đã chạy

| Bộ kiểm tra | Kết quả / phạm vi |
|---|---|
| Build solution .NET 11 | Thành công, 0 lỗi/cảnh báo |
| `SIMS.Tests` | **144/144 qua**, không skip; gồm 121 ca không phụ thuộc SQL Server và 23 ca SQL Server |
| 20 test Repository/Service SQL Server | Mapping, null StudentCode, chỉ nhận Active, role/quyền, roster đổi, lớp chưa phân công, insert/update qua context mới, giữ lịch sử, Serializable, rollback, FK/unique/check, lưu đồng thời, hủy; ghi chú Unicode/500 ký tự/sửa/xóa/từ chối quá độ dài và số P/A/L tách đúng theo buổi |
| 3 test schema cũ | Bổ sung ràng buộc và chạy lại giữ dữ liệu; từ chối dữ liệu trùng; thêm cột Note giữ bản ghi và không ghi đè ghi chú khi chạy lại |
| HTTP smoke ứng dụng chính | **21 kiểm tra qua**: cookie đăng nhập thật, điều hướng menu, đọc form, giảng viên khác/Student bị chặn, anti-forgery, save/redirect/read, flash một lần; ghi chú quá dài không ghi một phần, đọc lại tiếng Việt/xuống dòng, escape HTML và khôi phục trạng thái/ghi chú gốc |
| Demo .NET 10 | **68/68 test qua**, gồm test Service dùng chung; đã xác minh Repository bộ nhớ commit/rollback ghi chú. Không cộng vào 144 vì có ca dùng chung |
| Chrome headless | **20 kiểm tra qua**: đăng nhập thật, thẻ/phiếu riêng, radio/phím mũi tên, hàng loạt, bộ đếm, giữ Note, cảnh báo/hủy điều hướng, một trạng thái mỗi người, POST Preview và quay lại danh sách; cả hai màn không tràn ngang ở 320/375/414/768px, nút trạng thái ít nhất 44px, Note đủ rộng |
| Đối chiếu SQL sau smoke | Mỗi bảng vẫn 15 bản ghi; unique index tồn tại; check constraint đang bật và trusted; không còn database test |

Test SQL Server tạo database riêng `SIMS_AttendanceTests_<GUID>` và chỉ xóa đúng database do fixture tạo. Mặc định dùng LocalDB; máy khác có thể đặt `SIMS_TEST_SQLSERVER` thành kết nối server kiểm thử cho phép tạo/xóa database. Fixture luôn thay tên database bằng tên ngẫu nhiên, không dùng database SIMS làm đích test.

```powershell
# Toàn bộ test, yêu cầu SQL Server LocalDB hoặc SIMS_TEST_SQLSERVER
dotnet test SIMS.slnx

# Khi chỉ cần bộ hiện có không phụ thuộc SQL Server
dotnet test SIMS.slnx --filter "Category!=SqlServer"

# 23 test với database SQL Server riêng
dotnet test SIMS.slnx --filter "Category=SqlServer"

# Chạy sau khi SIMS đã mở ở localhost:5053; dùng tài khoản và dữ liệu seed phát triển
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Test-AttendanceSmoke.ps1

# Chrome với profile tạm riêng; kiểm tra tương tác/responsive và xuất ảnh vào Temp
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Test-AttendanceBrowser.ps1
```

Smoke script đổi trạng thái/ghi chú qua form thật rồi khôi phục qua form trong `finally`. Script yêu cầu các dòng ban đầu đã có P/A/L để có thể khôi phục; không tự seed hay sửa trực tiếp database. Browser script xem danh sách/phiếu thật rồi kiểm tra thay đổi/POST trên Preview ba sinh viên, không sửa dữ liệu SIMS. Đã xem ảnh desktop/mobile; chưa thử điện thoại vật lý. Ảnh nằm ở thư mục Temp do script in ra, không đưa profile Chrome vào repo.

Demo tùy chọn vẫn nhắm .NET10. Lượt kiểm tra cũ dùng SDK10; lượt bàn giao helper/hướng dẫn đã build/test demo bằng SDK11 với DLL qua dotnet (`UseAppHost=false`). Máy mới vẫn cần runtime/targeting pack phù hợp để chạy demo, solution chính cũng nhắm .NET 10.

## 6. Phần tiếp theo

Đã có lịch sử/thời khóa biểu Student, Observer SQL/nhắc nền hai mốc, helper/hướng dẫn test chung và lệnh thu coverage chạy được (tài liệu14,15,17). Còn báo cáo P6/M4/D2. Phối hợp Hiếu về nhập ca/giờ/phòng và Thắng về nơi gọi helper sau commit, cùng nghiệm thu tích hợp toàn nhóm, được để sau theo yêu cầu người dùng. Email/push ngoài phạm vi hiện tại. Đã chuẩn bị staging/message, chưa tạo commit hoặc push.
