# Kiểm thử các luồng SQL Server của phần Ngọc

Ngày chạy: 2026-12-05. Yêu cầu: kiểm thử các luồng với dữ liệu SQL Server và **không xóa database SIMS của người dùng**.

Đây là bằng chứng lịch sử của lượt QA ngày05/12, trước khi người dùng yêu cầu đổi ngày mẫu sang tháng12/2026. Nhận xét về dữ liệu2025 và số278 test dưới đây chỉ áp dụng tại thời điểm đó. Trạng thái màn/ngày hiện tại ở tài liệu15; hướng dẫn/helper và kết quả test mới ở tài liệu17. Không sửa lại bằng chứng trước/sau của lượt cũ thành kết quả của lượt mới.

## 1. Kết quả

- **278/278 test đạt**, 0 lỗi, 0 bỏ qua; TRX xác nhận 156 ca dùng SQL Server và 122 ca không phụ thuộc SQL Server.
- Đã bổ sung 12 ca DatabaseFlowAcceptanceTests, nằm trong tổng 278; kiểm thử HTTP dùng đăng nhập cookie thật, Controller/Service/Repository thật và SQL Server.
- **63 kiểm tra Chrome đạt**: 48 cho bảy màn/ba vai trò/responsive và 15 cho lọc lớp/tìm kiếm/Back/Reset của Student.
- Không phát hiện lỗi mới trong các trường hợp đã chạy; không thay mã nghiệp vụ hoặc schema SIMS trong lượt kiểm thử này.
- App vẫn chạy tại http://localhost:5053, Login HTTP 200.

Bằng chứng: [TRX toàn bộ bộ test](C:/Users/BICH_NGOC/AppData/Local/Temp/sims-sql-flow-qa-74cc8344e95c4c138fc8b32aa32122bb/sql-flows.trx), [dấu vân tay trước](C:/Users/BICH_NGOC/AppData/Local/Temp/sims-sql-flow-qa-74cc8344e95c4c138fc8b32aa32122bb/database-before.txt), [dấu vân tay sau](C:/Users/BICH_NGOC/AppData/Local/Temp/sims-sql-flow-qa-74cc8344e95c4c138fc8b32aa32122bb/database-after.txt).

## 2. Tách biệt database

AttendanceSqlServerFixture luôn tạo tên ngẫu nhiên `SIMS_AttendanceTests_<GUID>` và ghi đè InitialCatalog khi tạo connection. Có kiểm tra tên chính xác/prefix trước khi dọn database test. Bộ acceptance mới cũng kiểm tra tên database khác SIMS trước khi bắt đầu.

Mọi POST lưu/sửa/xóa và kiểm thử lỗi/rollback/schema chạy trên database test riêng, không trên SIMS. HTTP host kiểm thử dùng cổng loopback ngẫu nhiên và DbContext từ fixture. Test đã dọn xong các database GUID riêng; số database test còn lại là 0.

Trên ứng dụng SIMS đang chạy, Chrome chỉ đăng nhập/đăng xuất và đọc các trang. Nội dung có dữ liệu test được xem bằng HTML MVC xuất từ host SQL riêng; không gửi form snapshot vào SIMS. Ca loading của form soạn chặn submit bằng preventDefault.

## 3. Các luồng đã kiểm chứng

| Luồng | Kết quả và kiểm tra chính |
|---|---|
| Teacher mở lớp/buổi và lưu điểm danh | POST thật P/L/A + ghi chú Unicode, đọc lại SQL, mở lại form; số lượng bản ghi đúng, bỏ qua TeacherId/tên sinh viên giả từ form |
| Teacher sửa điểm danh/xóa ghi chú | P đổi thành A, sửa note rồi để trống; SQL cập nhật cùng cặp buổi/sinh viên, không thêm trùng; Student thấy kết quả mới |
| Student xem lịch sử | Chỉ thấy điểm danh và note của mình, P/L/A/total đồng bộ, giữ lịch sử cũ khi rút lớp |
| Student lọc lớp/tìm kiếm | Dữ liệu hai lớp với trạng thái khác nhau; auto-filter, All, kết hợp từ khóa, empty/reset và Back; có Chrome dùng CLS01/CLS13 hiện có |
| Thời khóa biểu | Đủ sáu ca từ SQL, ca/phòng thật trong dữ liệu test, biên chủ nhật/thứ hai, tuần trước/sau, UTC+7 qua ngày mới, chỉ lớp ghi danh hiện tại |
| Teacher gửi thông báo lớp | Chỉ lớp phụ trách/Student Active, SQL lưu cả thông báo và người nhận; người nhận đọc được nội dung encode, giữ ReadAt khi gửi lại |
| Admin gửi thông báo | School/Major/Class được tính người nhận từ SQL; không cho form tự quyết định danh sách người nhận |
| Admin xóa thông báo | Chỉ thông báo của mình, xóa mềm; ẩn khỏi hộp thư nhưng giữ ReadAt/lịch sử và không xóa thông báo tự động |
| Hộp thư Student | Ghép thủ công/tự động, count All/Unread, phân trang, đọc riêng/đọc tất cả, không cập nhật mục của người khác |
| Thông báo bài tập | Helper lấy bài đã lưu, kiểm tra Teacher/lớp, chốt EventId/roster, Publisher ghi SQL; retry/cancel/lỗi một phần không trùng hoặc reset ReadAt |
| Nhắc hạn 24 giờ và 2 giờ | Đúng biên thời gian, không gửi trước mốc/quá hạn, không dồn hai mốc sau downtime; đổi/khôi phục hạn và roster, worker đồng thời/retry/rollback |
| Phân quyền và dữ liệu sai | Student/Admin/Teacher khác bị chặn POST điểm danh dù có cookie và CSRF; cookie Teacher cũ bị chặn sau khi role SQL đổi; thiếu CSRF, mã trạng thái lạ, thiếu/trùng/ngoài lớp, note >500 không ghi dở |
| Ràng buộc và schema | Unique/FK/check, lỗi ghi và hủy rollback; các script nâng cấp được chạy lại trong DB test và giữ dữ liệu thử hiện có |

Nhắc hạn dùng TimeProvider điều khiển trong test để đi qua các mốc, không chờ 24 giờ thật. Đây vẫn là giao dịch/lưu trữ SQL thật. Bảy màn được kiểm tra Chrome ở 320/375/414/768px; chưa có thử nghiệm trên điện thoại vật lý.

## 4. Đối chiếu SIMS trước và sau

**Database SIMS không bị xóa hoặc tạo lại:** DatabaseId vẫn 5 và create_date giữ nguyên `2026-12-05T17:00:36.557`.

Đã đọc số bản ghi và SHA-256 của JSON có thứ tự ổn định trên cả 15 bảng. Không xuất nội dung bảng users/mật khẩu hoặc nội dung thông báo vào báo cáo hash.

- 12/15 bảng có count và fingerprint giữ nguyên.
- `attendances`: vẫn 15 bản ghi, fingerprint thay đổi; trạng thái hiện tại P=5, L=6, A=4.
- `announcements`: 4 → 5 bản ghi.
- `announcement_recipients`: 15 → 16 bản ghi.
- Ghi nhận thông báo mới “học bù”, gửi từ tài khoản teacher@sims.edu tới CLS07, thời điểm 2026-12-05T16:30:49.6851208Z; nội dung này khác dữ liệu probe/fixture của bộ test.
- Đã hỏi người dùng có tự thao tác đồng thời không; chưa có xác nhận tại thời điểm lập báo cáo. Không kết luận toàn bộ dữ liệu không đổi và không tự hoàn tác các thay đổi phát sinh trên SIMS.

Các số đếm/fingerprint trước/sau được giữ trong hai file bằng chứng phía trên. Những thay đổi được quan sát trong khoảng chạy kiểm thử, không được gán nguyên nhân khi chưa có xác nhận.

## 5. Lệnh chạy lại

```powershell
dotnet test SIMS.slnx --no-restore --logger "trx;LogFileName=sql-flows.trx" --results-directory "$env:TEMP/sims-sql-flow-results"
dotnet test SIMS.Tests/SIMS.Tests.csproj --filter FullyQualifiedName~DatabaseFlowAcceptanceTests
```

Xuất snapshot MVC rồi chạy Chrome theo tài liệu 15 hoặc tools/Test-PrototypeScreensBrowser.ps1. Thư mục bằng chứng của lượt này:

- TRX/snapshots: `C:/Users/BICH_NGOC/AppData/Local/Temp/sims-sql-flow-qa-74cc8344e95c4c138fc8b32aa32122bb`
- Bảy màn: `%TEMP%/sims-seven-screens-ui-35dd6658e54946e5a665105ff7bbbd2c`
- Bộ lọc: `%TEMP%/sims-attendance-filter-ui-d499a8cc75294003915e53226097a0b7`

## 6. Giới hạn tích hợp

Chưa có module tạo bài tập của Thắng để nghiệm thu thao tác tạo bài tập qua UI nguồn; phần helper/Publisher/SQL/nhắc hạn/hộp thư đã được test bằng bài tập được lưu trong DB test. Lịch mẫu của SIMS vẫn là năm 2025 và chưa nhập ca/phòng; dữ liệu test có đủ sáu ca để kiểm tra chức năng lịch mà không sửa lịch của người dùng. Chưa commit/push.
