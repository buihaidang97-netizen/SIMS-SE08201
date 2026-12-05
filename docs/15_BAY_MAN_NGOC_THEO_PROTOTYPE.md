# Bảy màn của Ngọc theo prototype

Cập nhật 2026-12-05. Người dùng đã yêu cầu triển khai đủ bảy màn trong danh sách đối chiếu với `prototype/index.html`, gồm cả lịch sử/thời khóa biểu Student và thông báo thủ công Teacher/Admin. Đây là phạm vi đã được người dùng chấp nhận, mở rộng phân công phiên bản đầu; không cần hỏi lại về việc có làm bốn màn mới này không.

**Cập nhật mới nhất 2026-12-06 — đổi ngày và chạy lại:** người dùng yêu cầu đưa dữ liệu năm 2025 vào tháng 12/2026. Đã dừng đúng process SIMS, tạo backup COPY_ONLY/CHECKSUM và RESTORE VERIFYONLY thành công, áp dụng `tools/sql/MoveSeedDatesToDecember2026.sql` rồi khởi động lại project với mã mới tại http://localhost:5053. Script chỉ cập nhật ngày và năm học kỳ của 15 bộ mẫu CLS01..CLS15, có guard nhận diện mẫu/ngày cũ hoặc mới, từ chối dữ liệu mơ hồ/đã sửa hoặc đã có lịch sử thông báo bài tập. Không chạy script này tự động ở startup. Seeder của database mới dùng cùng bộ ngày; database đã có user không được seed lại.

| Dữ liệu | Khoảng ngày mới |
|---|---|
| Ghi danh | 01–15/12/2026 |
| Buổi học | 02–16/12/2026 |
| Hạn nộp | 16–30/12/2026 |
| Ngày nộp | 17–31/12/2026 |

Giữ mỗi ghi danh trước buổi học một ngày, hạn sau buổi học 14 ngày, bài nộp muộn một ngày như trạng thái mẫu cũ. Semester chỉ đổi tiền tố năm 2025 thành 2026, giữ hậu tố .1/.2. Không đổi User.CreatedAt/ngày sinh, ngày gửi/đọc thông báo, P/A/L, ghi chú, điểm, ID hoặc quan hệ. Ca/giờ/phòng vẫn chưa được nhập: xem buổi học ở mục **Buổi học chưa được phân ca** dưới bảng lịch. Lịch tuần có thể bao gồm ngày 30/11 ở đầu tuần chứa 02/12; ngày buổi học thực tế đều trong tháng 12.

Đối chiếu ngay sau cập nhật: DBId5/create_date2026-12-05T17:00:36.557 giữ nguyên; số bản ghi cả 15 bảng giữ nguyên; hash SHA256 cả 10 bảng không liên quan giữ nguyên; hash các trường ngoài ngày/học kỳ trong 5 bảng cập nhật giữ nguyên. Giữ đủ 15 attendance,5 announcements,16 recipients. Test DB còn lại 0. Backup và bằng chứng: `%TEMP%/sims-december-2026-fd4ca430ada341d7991e69b5f6ff2ee4/` (SIMS-before.bak, database-before/after.txt, unchanged-fields-before/after.txt, december-2026.trx và snapshots).

Kiểm chứng lượt đổi ngày: **306/306 test đạt**, không fail/skip, compile không cảnh báo/lỗi (163 SQL+143 không phụ thuộc SQL); thêm 4 ca SQL cho seed mới, chuyển dữ liệu cũ/chạy lại, từ chối ngày người dùng sửa hoặc thêm buổi mơ hồ không partial update. **68 kiểm tra Chrome đạt**: 48 bảy màn/responsive từ snapshot MVC mới và login thật ba role,20 lọc lớp/ngày mới/tuần học trên SIMS thật. Ảnh bảy màn: `%TEMP%/sims-seven-screens-ui-5533ecf9488d42c3b1213e2b1c4ebace`; ảnh ngày/lịch/bộ lọc cuối: `%TEMP%/sims-attendance-filter-ui-fea4b533ffcd4b299fe440359bf69433`. Script filter hỗ trợ `-CheckDecember2026Dates`, dùng reduced-motion và hoàn tất animation trước ảnh toàn trang. Các mốc 2025/265 test ở các phần dưới là lịch sử trước lần đổi ngày; kết quả/helper test chung mới hơn ở tài liệu17.

## 1. Màn hình và đường dẫn

| Vai trò | Màn | URL |
|---|---|---|
| Teacher | Danh sách lớp/buổi điểm danh | `/Attendance` |
| Teacher | Chi tiết điểm danh P/A/L, ghi chú, tất cả Có mặt, lưu/sửa | `/Attendance?classRoomId=...&classSessionId=...` |
| Student | Lịch sử điểm danh cá nhân | `/Student/Attendance` |
| Student | Thời khóa biểu theo tuần | `/Student/Schedule` |
| Student | Hộp thư thông báo tự động và thủ công | `/Notifications` |
| Teacher | Soạn/gửi thông báo lớp, xem đã gửi | `/Teacher/Notifications` |
| Admin | Soạn/gửi thông báo theo phạm vi, xem/xóa đã gửi | `/Admin/Notifications` |

Menu từng vai trò đã nối vào các màn thật. Các URL cũ `/Modules/Attendance` (Student/Teacher) và `/Modules/Schedule` (Student) chuyển tới màn tương ứng. Menu điểm danh Admin được bỏ để khớp prototype: prototype không có màn điểm danh Admin riêng. Dashboard, quản lý lớp, học liệu, bài tập, bảng điểm, báo cáo và hồ sơ vẫn theo phần việc của các thành viên khác, không được coi là đã hoàn thành trong lượt này.

## 2. Điểm danh và thời khóa biểu

- StudentLearningController → IStudentLearningService → IStudentLearningRepository → SQL. Actor chỉ lấy từ cookie, kiểm tra role hiện tại; không nhận StudentId từ form/query.
- Lịch sử chỉ đọc Attendance của chính sinh viên, giữ kết quả cũ khi đã rút lớp. Có lọc lớp, tìm theo ngày dd/MM/yyyy/lớp/môn/ghi chú, thống kê P/A/L và nhóm theo tuần thứ hai–chủ nhật. Tỷ lệ Có mặt đúng giờ là P / số bản ghi đã điểm danh; không tính các buổi chưa có bản ghi là vắng.
- Lịch tuần lấy lớp ghi danh đúng `Active` (ordinal), hiện tại là ngày UTC+7. Chuyển tuần trước/sau, tuần này, chọn tuần có dữ liệu hoặc đến ngày bất kỳ. Bảng gồm sáu ca theo prototype, hiển thị đúng kết quả riêng của sinh viên; buổi chưa điểm danh có trạng thái hôm nay/sắp diễn ra/chưa điểm danh, không tự gán A.
- ClassSession thêm các trường nullable: SlotNumber 1–6, StartTime/EndTime, Room tối đa 50 ký tự. Check không cho lưu ca thiếu giờ hoặc giờ kết thúc trước/bằng bắt đầu. Dữ liệu cũ giữ nguyên; chưa có ca/phòng sẽ hiển thị rõ và có danh sách buổi chưa phân ca dưới lịch, không bỏ mất buổi.
- Teacher tiếp tục dùng Controller/Service điểm danh đã có. DTO/ViewModel bổ sung ca/phòng/giờ và nhãn sắp diễn ra/đang diễn ra/đã kết thúc, không hiển thị LIVE giả. Đây là nhãn thông tin; vẫn giữ quyền sửa lịch sử hiện có, chưa áp thêm khóa thời gian hoặc khóa sổ.
- Module quản lý lớp/buổi của Hiếu cần nhập thông tin ca/giờ/phòng khi tạo/sửa lịch. Không tạo màn quản lý lịch thay Hiếu. Bảng lịch và lịch sử có cuộn ngang trong thẻ trên mobile, kèm hướng dẫn.

## 3. Thông báo thủ công và hộp thư chung

- AnnouncementsControllerBase và hai Controller TeacherAnnouncements/AdminAnnouncements → IAnnouncementService → IAnnouncementRepository. Quy tắc quyền/phạm vi/người nhận ở Service; Repository thực hiện truy vấn và lưu SQL.
- Hai bảng mới `announcements` và `announcement_recipients`; không đổi cấu trúc hay dữ liệu bảng `student_notifications` cũ. Lưu tiêu đề ≤500, nội dung ≤4000, người gửi/tên người gửi, phạm vi/nhãn phạm vi, thời điểm UTC và từng người nhận/ReadAt.
- Teacher chỉ chọn lớp đang phụ trách, người nhận là User role đúng STUDENT và Enrollment đúng Active. Admin chọn School/Major/Class; các màn hiện tại gửi đến **sinh viên** trong phạm vi tương ứng. Giao diện giải thích rõ người nhận; không có hộp thư riêng cho giảng viên/Admin trong bảy màn này.
- School: toàn bộ User có role STUDENT hiện tại. Major: Student có MajorId tương ứng. Class: Student ghi danh Active. Danh sách được chốt lúc gửi; không tự thêm người mới ghi danh vào thông báo cũ. Không có người nhận thì báo lỗi và không ghi thông báo rỗng.
- Lưu thông báo và toàn bộ người nhận trong cùng transaction Serializable, có sp_getapplock theo database để xử lý gửi đồng thời. RequestId GUID theo form; gửi lại cùng mã/nội dung không tạo trùng. Mã cũ với nội dung khác bị từ chối. Hủy/lỗi rollback cả lần gửi.
- Danh sách đã gửi chỉ gồm thông báo của người đang đăng nhập, phân trang 20, có số người nhận/đã đọc. Admin chỉ xóa thông báo do mình gửi; xóa mềm để ẩn khỏi danh sách/hộp thư, giữ ReadAt/lịch sử trong database. Teacher không có thao tác xóa trong prototype.
- Student inbox ghép thông báo tự động và thủ công theo ngày mới nhất, phân trang/count All/Unread chung. Thông báo thủ công có nội dung, người gửi và phạm vi; không hiện hạn nộp giả. Có POST riêng MarkAnnouncementRead; MarkAllRead cập nhật cả hai nguồn cùng transaction. Chỉ cập nhật mục sở hữu, không thay ReadAt đã có, không đánh dấu thông báo đã thu hồi.
- Các POST có anti-forgery và PRG; kiểm tra role trong database, nội dung Razor encode, tên người nhận không lấy từ form. Form soạn có trạng thái đang gửi; đổi phạm vi cập nhật lựa chọn đích; xóa có xác nhận.

## 4. Chạy và tự kiểm tra

Database đã có cần nâng cấp trước khi chạy mã mới:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -d SIMS -b -f 65001 -i tools/sql/UpgradeNgocPrototypeScreens.sql
dotnet build SIMS.slnx
dotnet test SIMS.slnx
dotnet run --project SIMS/SIMS.csproj --launch-profile http
```

Script thêm cột nullable và hai bảng/index/check/FK, có thể chạy lại; không xóa hoặc gán dữ liệu giả vào bản ghi cũ. EnsureCreated không cập nhật schema cũ. Đã áp dụng thành công trên LocalDB SIMS; 15 User/15 Assignment/15 Attendance/15 ClassSession và checksum các trường cũ giữ nguyên. Thông báo/lịch tự động và thủ công vẫn chưa có bản ghi thử trong SIMS.

Tại http://localhost:5053, mật khẩu chung `123456`:

1. `teacher@sims.edu`: mở Điểm danh, chọn buổi, lưu/sửa trạng thái và ghi chú; mở Thông báo lớp, chọn CLS01, gửi một thông báo tự nhập.
2. Đăng xuất, đăng nhập `an@sims.edu`: mở Điểm danh để xem kết quả của mình, Thông báo để đọc thông báo mới. Sau cập nhật 2026-12-06, CLS01 là 02/12/2026 (tuần 30/11–06/12), CLS13 là 14/12/2026 (tuần 14–20/12); chọn tuần từ dropdown. Các buổi chưa được phân ca/phòng nằm ở danh sách chưa phân ca dưới bảng lịch.
3. `admin@sims.edu`: mở Thông báo hệ thống, thử phạm vi; danh sách đã gửi có nút Xóa. Thông báo đã xóa sẽ biến mất khỏi hộp thư Student nhưng không mất lịch sử ReadAt trong SQL.

## 5. Kiểm chứng

Cập nhật sửa lỗi bộ lọc lớp: dropdown lịch sử Student tự gửi GET khi đổi lớp, giữ từ khóa tìm kiếm và đồng bộ bảng/thống kê. Khi quay lại bằng Back, form khôi phục đúng bộ lọc của dữ liệu đã render. Thêm ca HTTP có hai lớp với kết quả khác nhau; nhóm màn hiện **34/34 test đạt**, cộng **15 kiểm tra Chrome** riêng cho tự lọc/Back/All/search/reset/mobile trên CLS01/CLS13. Script `tools/Test-StudentAttendanceFilterBrowser.ps1` chỉ đọc dữ liệu, không lưu/xóa. Các mốc toàn solution và trình duyệt bảy màn bên dưới là kết quả của lần bàn giao trước bản sửa nhỏ này.

- Full solution: **265/265 test đạt**, không skip (232 trước +33 SQL/HTTP mới), tổng 122 ca không phụ thuộc SQL và 143 ca SQL. Build/test compile 0 lỗi/cảnh báo. Sau chỉnh nhãn lịch/menu, chạy lại ca HTTP toàn luồng thành công.
- `PrototypeScreensIntegrationTests`: riêng tư dữ liệu, role/ghi danh hiện tại, lớp ngoài quyền, bộ lọc/ngày sai, mốc tuần/UTC+7, lịch sử khi rút lớp, ba phạm vi thông báo, gửi trùng/đồng thời, lỗi SQL rollback, thu hồi thông báo/giữ ReadAt, hộp thư hai nguồn/phân trang/mark all, anti-forgery, HTTP cookie thật và nâng cấp schema chạy lại.
- Chrome **48 kiểm tra đạt**: login ba role trên ứng dụng chính, bảy màn thật; snapshot HTML MVC từ database test riêng cho trạng thái có dữ liệu; 320/375/414/768px không tràn ngoài trang, nút ≥44px; đổi phạm vi, trạng thái đang gửi, encode và nhãn trạng thái không tràn khỏi thẻ lịch. Đã xem ảnh desktop/mobile, chưa kiểm tra điện thoại vật lý. Không gửi form snapshot vào SIMS.

```powershell
$env:SIMS_PROTOTYPE_UI_SNAPSHOT = Join-Path $env:TEMP 'sims-prototype-seven-screens'
dotnet test SIMS.Tests/SIMS.Tests.csproj --filter FullyQualifiedName~TeacherToStudentHttpFlow_ValidatesCsrfAndRendersAllPrototypeScreens
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Test-PrototypeScreensBrowser.ps1 -SnapshotDirectory $env:SIMS_PROTOTYPE_UI_SNAPSHOT
```

## 6. Việc phối hợp còn lại

Thông báo bài tập mới và nhắc hạn24h/2h dùng helper/Observer/worker tài liệu13–14, nghiệp vụ ở Service và subscriber SQL đã có. Hướng dẫn/helper test chung, TRX/coverage đã hoàn thành ở tài liệu17; các hướng dẫn cũ đã cập nhật, số test trước đây giữ theo mốc lịch sử. Còn báo cáo P6/M4/D2; phối hợp Hiếu nhập ca/giờ/phòng và Thắng ghép nguồn bài tập, cùng nghiệm thu tích hợp toàn nhóm, được để sau theo yêu cầu người dùng. Thông báo từ các màn nguồn khác và email/push không thuộc bảy màn đã chốt. Đã chuẩn bị staging/message theo tài liệu18, chưa tạo commit hoặc push.
