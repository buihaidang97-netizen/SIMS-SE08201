# Nhật ký – HIẾU (Ngành / Môn / Lớp / Ghi danh)

<!-- Thêm mục mới lên trên cùng. Xem mẫu trong README.md cùng thư mục. -->

## 2026-12-08 (tìm kiếm + bộ lọc nhanh 3 trang Admin, xếp SV tự tìm)
- Làm gì: đổi tiêu đề thành "Quản lý chuyên ngành / môn học / lớp học"; thêm thanh tìm kiếm, select và bộ lọc nhanh có số đếm cho 3 trang (theo prototype). Ô tìm "Xếp sinh viên vào lớp" ở trang Chi tiết lớp tự tìm khi gõ, giữ SV đã tick qua các lần tìm.
- Làm thế nào: mỗi Service thêm `GetListAsync` (giữ `GetAllAsync`): lọc từ khóa + select → đếm chip trên tập đó → áp chip. Dùng chung `ListSearch`, `ListChip` + `_ListChips`, `admin-list-filter.js` (fetch thay bảng + chip, `replaceState`, tắt JS vẫn GET được). Môn học thêm số lớp / số lớp đang học (đếm theo ngày giống `ClassStatusRules`); lớp cũ chưa lưu MajorId lấy ngành của môn. Xếp SV: `class-enroll.js`, server giữ nguyên. Không migration, không đụng file của người khác.
- Test: Unit 40 (lọc 3 Service + controller), Integration 4 (SQL thật), E2E 1 (3 trang + xếp SV qua 2 lần tìm). Toàn bộ 762/762 xanh.
- Vướng / còn lại: menu bên trái giữ tên cũ (chỉ đổi tiêu đề trang). Bảng Lớp học ở màn 1280px vẫn cuộn ngang tới nút Xóa (có từ trước).

## 2026-12-08 (lớp phụ trách – lọc nhanh, chặn buổi chưa bắt đầu, nhật ký sửa điểm danh)
- Làm gì: trang danh sách đổi tiêu đề "Quản lý lớp học", hiện "Giảng viên <tên>" căn giữa; tìm kiếm tự chạy khi gõ + bộ lọc nhanh Tất cả / Đang dạy / Chưa mở / Có lịch hôm nay (giữ nút Lọc). Chặn điểm danh buổi chưa tới giờ bắt đầu ca. Buổi đã điểm danh hiện nút "Chỉnh sửa"; lưu lại phải xác nhận, lần sửa được ghi nhật ký và Admin xem ở trang "Nhật ký sửa điểm danh".
- Làm thế nào: lọc vẫn ở `TeacherClassService` (`TeacherClassQuickFilter`, số đếm theo từ khóa + ngành), JS fetch thay lưới thẻ. Trong `AttendanceService` của Ngọc (đã báo Ngọc): giờ VN qua `TimeProvider`, buổi mở từ giờ bắt đầu ca (không có ca thì 00:00) → `SessionNotStarted` (409), phiếu chỉ xem, ẩn nút Lưu; lưu phiếu đã có điểm danh mà có thay đổi → ghi `attendance_edits` (migration `AddAttendanceEdits`, Details JSON cũ → mới) cùng giao dịch. `AttendanceEditsController` (Admin). Đụng file chung: `SimsDbContext`, `_Layout` (+1 menu Admin), `Program.cs` (+2 dòng DI).
- Test: thêm Unit 21 (lọc nhanh, quy tắc giờ ca, nhật ký sửa), Integration 4, E2E 1 (lớp chưa bắt đầu) + mở rộng E2E luồng chính (Chỉnh sửa → xác nhận → Admin xem). Toàn bộ 722/722 xanh.
- Vướng / còn lại: xác nhận chỉnh sửa nằm ở giao diện; gửi thẳng request vẫn lưu được nhưng luôn bị ghi nhật ký. Chưa chạy migration trên DB thật (tự chạy khi khởi động lại app).

## 2026-12-08 (lớp phụ trách – chuyển điểm danh sang trang của Ngọc)
- Làm gì: trang chi tiết Lớp phụ trách chỉ hiển thị thông tin như prototype; bấm buổi học (Điểm danh / Xem-Sửa / Chi tiết) sang trang Điểm danh của Ngọc. Sửa trang của Ngọc (đã báo Ngọc): vừa 1 màn hình, nút "Lưu điểm danh" góc phải thanh tiêu đề, chỉ bảng cuộn, chọn trạng thái không tải lại, tô dòng đã đổi + đếm thay đổi, bấm Lưu gửi 1 lần rồi chỉ làm mới phiếu; "Quay lại lớp" về đúng lớp (`returnUrl`, chỉ URL nội bộ). Sửa test host của Ngọc: thêm 2 dòng DI Dashboard (3 test lỗi sẵn trên `main` sau PR #14).
- Làm thế nào: bỏ điểm danh trong trang lớp (Board/SaveAttendance, `_Board`, `teacher-class.js`). Trang của Ngọc không đổi service/dữ liệu (vẫn `IAttendanceService.SaveAsync`); `attendance.js` gửi form bằng fetch, server trả trang (thành công sau redirect hoặc lỗi kiểm tra) → thay riêng phiếu. Giữ markup mà test của Ngọc dựa vào.
- Test: Unit 20; Integration 4 (luồng chi tiết lớp → phiếu → lưu → quay lại lớp trên SQL thật, returnUrl ngoài bị bỏ qua, antiforgery); E2E 1 luồng đầy đủ từ đăng nhập. Toàn bộ 696/696 xanh.

## 2026-12-07 (lớp phụ trách – giảng viên)
- Làm gì: màn "Lớp phụ trách" cho Giảng viên (nhánh `feat/hieu-teacher-classes`): danh sách lớp mình dạy (lọc từ khóa + ngành, trạng thái, lịch, tiến độ, sĩ số) và trang chi tiết vừa 1 màn hình có điểm danh ngay trong trang (nút "Lưu điểm danh" góc phải, chỉ bảng cuộn).
- Làm thế nào: `TeacherClassRepository` chỉ đọc; `TeacherClassService` tính trạng thái buổi Past/Today/Upcoming, chuyên cần = (P+L)/đã điểm danh, buổi mặc định (hôm nay → buổi gần nhất đã qua → buổi đầu). **Phiếu điểm danh đọc/ghi hoàn toàn qua `IAttendanceService` của Ngọc** (đủ danh sách SV, mã P/L/A, ghi chú do Ngọc chuẩn hóa, không mở giao dịch lồng) nên dữ liệu bảng `attendances` cùng một dạng với màn điểm danh của Ngọc; buổi sắp tới chỉ xem. `teacher-class.js`: chọn trạng thái/ghi chú không tải lại trang, gom thay đổi, chỉ gửi 1 lần khi bấm Lưu (fetch + antiforgery) rồi thay partial `_Board` đã làm mới; đổi buổi cũng bằng fetch. Nút trạng thái dùng lại CSS `attendance.css` của Ngọc. Hàm dùng chung `ScheduleSummary`. Đụng file chung: 2 dòng DI `Program.cs`, menu GV trong `_Layout.cshtml`, bỏ `ModulesController.Classes()`.
- Test: Unit 36 (ScheduleSummary 4, service 22, controller 10); Integration 4 trên SQL thật, gồm đồng bộ 2 chiều với module điểm danh của Ngọc; E2E 1 (GV đăng nhập → lớp → điểm danh → lưu 1 lần, kiểm tra vừa 1 màn hình). Toàn bộ 705/708: 3 test `DatabaseFlowAcceptanceTests` của Ngọc lỗi sẵn trên `main` (Dashboard 500), không liên quan.
- Vướng / còn lại: integration test phát hiện 2 truy vấn EF không dịch được sang SQL (fake repo ở unit không bắt được), đã sửa. Sau khi PR này vào `main`: chuyển trang chi tiết lớp (Admin) sang dùng `ScheduleSummary`.

## 2026-12-07 (ghi danh)
- Làm gì: Xếp sinh viên vào lớp / Ghi danh cho Admin (nhánh `feat/hieu-enrollment`). Trang Chi tiết lớp dựng lại theo prototype `admin-class-show`: thêm ô tìm SV trong lớp, khối "Xếp sinh viên vào lớp" (tìm, lọc ngành, chọn nhiều, Chọn tất cả), nút Xóa SV khỏi lớp. Bỏ menu Admin "Ghi danh" và "Bài tập & chấm điểm". (2813276 → b78ca9b)
- Làm thế nào: mỗi quy tắc là 1 class `IEnrollmentRule` trong `Patterns/EnrollmentRules`: SV đang hoạt động, đúng ngành, chưa ở lớp, lớp còn chỗ. `EnrollmentService` chỉ chạy lần lượt các rule (SRP/OCP: thêm rule không sửa Service/Controller); lớp đã đóng thì chặn cả lô. Lưu trong giao dịch Serializable, sĩ số tính cả SV vừa nhận ở cùng lô. Xóa SV chặn khi đã có điểm danh/bài nộp. Đã chốt: bỏ giới hạn tín chỉ, bỏ tiên quyết, không làm SV tự đăng ký. Đụng file chung: 6 dòng DI `Program.cs`, bỏ 2 link `_Layout.cshtml`, bỏ `ModulesController.Enrollments()`. `HieuSeeder` thêm 8 SV demo HS0001–HS0008.
- Test: Unit 42 (13 rule + 20 service + 9 controller) + 2 `ClassController.Details` + 1 seeder; Integration 4 (SQL thật, phân quyền, antiforgery); E2E 1. Toàn bộ 667/667 xanh.
- Vướng / còn lại: seeder thành viên chỉ chạy ở Development nên E2E tự tạo lớp + SV. Bước sau: màn Lớp phụ trách của GV.

## 2026-12-07 (lớp học – điều chỉnh)
- Làm gì: trang Mở lớp bỏ ô Sức chứa/Học kỳ/Trạng thái; trạng thái lớp tự chuyển theo ngày; bảng xem nhanh lịch học thẳng cột; gợi ý ô nhập ngắn gọn (b1b3a96, 74c4206).
- Làm thế nào: `ClassStatusRules` tính Chưa mở / Đang học / Đã đóng theo ngày bắt đầu – buổi cuối mỗi lần đọc; sức chứa lấy theo phòng (mặc định 40), học kỳ suy từ ngày bắt đầu. Trang Sửa giữ Sức chứa + Học kỳ.
- Test: thêm 11 test `ClassStatusRulesTests`, cập nhật unit/integration/E2E; toàn bộ 543/543 xanh.

## 2026-12-07 (lớp học)
- Làm gì: Quản lý Lớp học cho Admin (nhánh `feat/hieu-class-management`): danh sách, mở lớp với thời khóa biểu, sửa, chi tiết, đổi lịch từng buổi + gửi thông báo, xóa.
- Làm thế nào: `ClassScheduleGenerator` sinh buổi từ các ô Thứ + Ca đã chọn (15 buổi + 2 ô/tuần = 7 tuần rưỡi); `ClassService` chặn trùng phòng/trùng GV (không lưu gì khi trùng), chọn Ngành trước rồi Môn phải thuộc ngành, GV phải TEACHER + Active, sức chứa ≥ SV đang học, xóa chỉ khi lớp chưa có dữ liệu (gợi ý Đóng lớp), đổi lịch khóa buổi đã điểm danh/lớp đóng và gửi thông báo qua `IAnnouncementService` của Ngọc. Buổi học luôn lưu đủ 2 bộ cột lịch cho module điểm danh. Thời khóa biểu (`class-form.js`) tải ô bận qua `GET /Class/Busy`, bấm ô tự điền đủ số buổi; cảnh báo (không chặn) khi lớp đông hơn phòng. Đụng file chung: 2 dòng DI `Program.cs`, 1 link menu Admin (giữ menu GV). `HieuSeeder` thêm lớp demo `H-CLS01`. (69cdeb5 → 60c38eb)
- Test: Unit 92 (generator 12, service 43, controller 24, ViewModel 13) + 2 test seeder; Integration 6 (SQL thật); E2E 1 (đăng nhập → mở lớp bằng thời khóa biểu → sửa → đổi lịch → xóa). Toàn bộ 527/527 xanh.
- Vướng / còn lại: GV chưa có hộp thư nên đổi lịch chỉ báo SV; màn "Lớp phụ trách" của GV và xếp SV vào lớp làm đợt sau.

## 2026-12-07 (test 3 tầng Chuyên ngành + Môn học)
- Làm gì: viết lại test 2 chức năng theo kim tự tháp Unit/Integration/E2E (nhánh `test/hieu-major-subject-tests`), mỗi chức năng 1 thư mục trong từng tầng: `Unit/Majors|Subjects`, `Integration/Majors|Subjects`, `E2E/Majors|Subjects`; hạ tầng riêng ở `Helpers/Hieu/`.
- Làm thế nào: Unit (81) tập trung Service với fake repository viết tay, thêm Controller (fake service) và ViewModel (DataAnnotations). Integration (9) dùng `WebApplicationFactory<Program>` chạy Program.cs thật trên DB SQL `SIMS_HieuTests_<GUID>` tự xóa: transaction `majors_subjects`, FK, collation, phân quyền, antiforgery. E2E (2) Playwright trên Kestrel thật + Edge có sẵn: thêm/sửa/xóa ngành, thêm môn có ngành + tiên quyết. Đụng `SIMS.Tests.csproj`: thêm 2 gói Mvc.Testing, Playwright. (5d7b763 → f910768)
- Test: toàn bộ 421/421 xanh; Integration + E2E chạy lại 3 lần ổn định; DB `SIMS` thật không bị ghi.
- Vướng / còn lại: tỷ lệ hiện ~88/10/2; khi thêm Lớp học/Ghi danh làm theo cùng khuôn.

## 2026-12-07 (môn học – điều chỉnh)
- Làm gì: bỏ giới hạn tín chỉ 1–6; môn tiên quyết chuyển thành **thông tin tham khảo**, không ràng buộc (3546bee, 459d82a).
- Làm thế nào: tín chỉ chỉ cần > 0. Ô/cột tiên quyết vẫn có (ghi chú "chỉ để tham khảo khi xếp lớp"); bỏ kiểm tra vòng và bỏ chặn xóa: xóa môn thì gỡ tham chiếu ở môn khác. Chỉ bỏ Id không tồn tại hoặc trỏ vào chính nó (tránh lỗi FK). Xóa chỉ bị chặn khi môn đã mở lớp hoặc có học liệu.
- Test: 18 test `SubjectServiceTests`, toàn bộ 344/344 xanh; thử app trên DB tạm (10 tín chỉ, tiên quyết hiển thị, vòng được chấp nhận).
- Vướng / còn lại: quy tắc ghi danh số 3 (đủ tiên quyết) không còn là ràng buộc; khi xếp lớp chỉ hiển thị môn tiên quyết để người xếp tham khảo.

## 2026-12-07 (môn học)
- Làm gì: Quản lý Môn học cho Admin (nhánh `feat/hieu-subject-management`): `SubjectRepository`, `SubjectService`, `Admin/SubjectController`, Views/Subject theo màn `admin-subjects`/`admin-subject-form`, thêm ô môn tiên quyết.
- Làm thế nào: mã in hoa không trùng, ngành phải tồn tại, tiên quyết phải tồn tại, khác chính nó và không tạo vòng (đi ngược chuỗi `PrerequisiteId`). Chặn xóa môn đã mở lớp, có học liệu hoặc là tiên quyết. `Subject.MajorId` là nguồn chính, repository giữ đúng 1 dòng `majors_subjects` khớp nó (transaction trên SQL Server). Đụng file chung: 2 dòng DI `Program.cs`, 1 link `_Layout.cshtml`, bỏ `ModulesController.Subjects()`. (dfb1bbf → 7305d00)
- Test: 16 test `SubjectServiceTests` + 1 test phân quyền. Thử app trên DB tạm: thêm/sửa đổi ngành (link chuyển theo), trùng mã, tín chỉ 7, tiên quyết là chính nó, vòng SUB01↔SUB06, xóa bị chặn, xóa thành công kèm link, Student/khách bị chặn.
- Vướng / còn lại: sẽ conflict nhỏ với nhánh Chuyên ngành (PR #5) ở menu và `ModulesController` khi cả hai vào `main`.
## 2026-12-07 (seed dữ liệu thành viên)
- Làm gì: hạ tầng seed theo thành viên (nhánh `chore/hieu-seeder-framework`): `ISeeder`, `SeederRunner`, `HieuSeeder` mẫu, tài liệu 19.
- Làm thế nào: `SeederRunner` tìm mọi class `ISeeder` bằng reflection, chạy theo `Order` sau `DbSeeder` (chỉ Development); seeder lỗi chỉ ghi log. `HieuSeeder` thêm ngành `H-SE`, `H-AI` và 5 môn có chuỗi tiên quyết, kiểm tra theo Code nên chạy lại không trùng. Đụng `Program.cs`: thêm 3 dòng sau `DbSeeder.Seed`. (4916a3e → 14e1a82)
- Test: 5 test `SeederRunnerTests`; chạy app 2 lần trên DB tạm: lần 2 không thêm bản ghi nào.
- Vướng / còn lại: cần cả nhóm đồng ý quy ước Order/tiền tố trong tài liệu 19.

## 2026-12-07
- Làm gì: Quản lý Chuyên ngành cho Admin (nhánh `feat/hieu-major-management`): `MajorRepository`, `MajorService`, `Admin/MajorController`, Views/Major (danh sách, thêm, sửa, xóa) theo màn `admin-majors`/`admin-major-form` của prototype.
- Làm thế nào: Service chuẩn hóa mã (trim + in hoa), chặn mã trùng (khi sửa bỏ qua chính nó), chặn xóa ngành còn môn/SV/lớp/thông báo tham chiếu (FK Restrict) và trả `MajorResult` thay vì ném lỗi. Danh sách đếm số môn và số SV (chỉ role STUDENT). Đụng file chung: thêm 2 dòng DI trong `Program.cs`, đổi link menu trong `_Layout.cshtml`, bỏ placeholder `ModulesController.Majors()`. (34693fb → 68e9cae)
- Test: 10 test `MajorServiceTests` + 1 test phân quyền; cả bộ 336/336 xanh. Đã thử app: danh sách 15 ngành, mã trùng, bỏ trống tên, xóa ngành đang dùng bị chặn, Student/khách bị chặn.
- Vướng / còn lại: chưa làm Môn học (nhánh riêng, sẽ cần chọn ngành từ module này).
