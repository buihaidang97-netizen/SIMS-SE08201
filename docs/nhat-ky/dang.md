# Nhật ký – ĐĂNG (Nền tảng + Auth)

## 2026-12-04
- Làm gì: dựng nền project SIMS (SIMS web + SIMS.Tests), lớp User + Auth đăng nhập.
- Làm thế nào: Entity User map bảng `users` của LMS; UserRepository/UserService (BCrypt),
  LoginController dùng cookie authentication + claim Role; seed sẵn admin/teacher/student.
  Quản lý người dùng để ở controller `Users` nên view nằm ở `Views/Users/`.
- Vướng: xong nền, 5 test UserService xanh. Tiếp theo: tạo repo + mời 3 người.

## 2026-12-07
- Làm gì: thêm luồng duyệt tài khoản sau đăng ký (`Inactive` / `Active` / `Rejected`), màn hình chờ xác nhận & thông báo từ chối (HOTLINE 19001001), hoàn thiện luồng 4 bước cho đăng nhập Google, xử lý các lỗi B1–B4 & C1, C4–C7 trong `docs/18`, thêm intro chữ SIMS và viền LED vàng cho trang đăng nhập/đăng ký.
- Làm thế nào:
  - Thêm trạng thái `UserStatuses.Rejected`, cập nhật `CK_users_Status` trong `SimsDbContext` và tạo EF Migration `AddRejectedUserStatus`.
  - Bổ sung `SetStatusAsync` / `ToggleStatusAsync` ở `UserService`, nút **Kích hoạt / Từ chối / Khóa** ở `UsersController` & `Views/Users/Index.cshtml`.
  - Tạo cửa sổ chờ `/Login/AccountStatus` (`Views/Login/AccountStatus.cshtml`) + middleware chặn truy cập trang khác khi `profile_incomplete` hoặc `account_status != Active`; thêm `OnValidatePrincipal` trong `Program.cs` để đồng bộ khóa/đổi quyền ngay lập tức.
  - Khóa `OtpPreview` chỉ chạy `IsDevelopment()`, băm BCrypt trước khi lưu `PendingOtp.PasswordHash`, thêm cooldown 45s cho `ResendOtp`, kiểm tra trùng Email/MSSV ở Register, Profile và Admin Create/Edit, bắt `DbUpdateException` khi xóa user có FK, thêm view `Denied.cshtml`.
- Kết quả: `dotnet build` 0 lỗi, 23/23 unit test (`UserServiceTests`, `OtpServiceTests`, `AuthorizationTests`) xanh. Chờ review PR trước khi merge vào `main`.

## 2026-12-07 (Dashboard 3 vai trò, bộ lọc `/Users`, `DangSeeder`)
- Làm gì: hoàn thiện trang Tổng quan (`Dashboard`) cho 3 vai trò Admin / Giảng viên / Sinh viên nối dữ liệu SQL Server thật kèm biểu đồ Chart.js, thêm tìm kiếm & bộ lọc cho `/Users`, và bổ sung `DangSeeder` (>= 15 bản ghi cho mọi bảng kể cả 6 bảng thông báo).
- Làm thế nào:
  - Dựng lớp `IDashboardRepository` / `DashboardRepository` (truy vấn chỉ đọc `AsNoTracking`) và `IDashboardService` / `DashboardService`, `DashboardController`, cùng các model tách riêng 1 class/file (`DashboardViewModel`, `DashboardKpiItem`, `DashboardChartData`, `DashboardSessionItem`, `DashboardAssignmentItem`, `DashboardPendingUserItem`, `DashboardNotificationItem`).
  - Thêm 2 biểu đồ Chart.js cho mỗi vai trò trong `Views/Dashboard/Index.cshtml`: Admin (sinh viên theo ngành + tỷ lệ điểm danh), Giảng viên (sĩ số theo lớp + tiến độ chấm bài), Sinh viên (tiến độ điểm + tỷ lệ điểm danh).
  - Thêm `SearchAsync(query, role, status, majorId)` xuyên 3 lớp cho `/Users` (tìm theo tên/email/MSSV, lọc vai trò, trạng thái, ngành).
  - Thêm `SIMS/SimsDB/Seed/Members/DangSeeder.cs` (`Order = 300`, idempotent) nạp dữ liệu demo cho 6 bảng thông báo đang trống và bổ sung user/enrollment/attendance/submission.
- Kết quả: `dotnet build` 0 lỗi, toàn bộ unit test (`DashboardServiceTests`, `UserServiceTests`, `SeederRunnerTests`) xanh, mở PR chờ review trước khi merge vào `main`.

## 2026-12-07 (Chọn chuyên ngành động, khóa quyền sửa hồ sơ SV, tách hàng chờ phê duyệt `Pending`)
- Làm gì: thêm chọn chuyên ngành động từ DB ở form đăng ký & onboarding Google; khóa quyền sửa Họ tên / MSSV / Chuyên ngành đối với sinh viên (chỉ Admin sửa được); tách rạch ròi cơ chế Khóa/Mở khóa (`/Users`: `Active`/`Inactive`) với cơ chế Phê duyệt đăng ký (`/Users/Pending`: `Pending`/`Rejected`) kèm tự động xóa đơn chưa duyệt/từ chối quá 7 ngày.
- Làm thế nào:
  - Thêm `UserStatuses.Pending` vào `CK_users_Status` và tạo EF Migration `AddPendingUserStatus`.
  - Đọc danh sách `Majors` từ `IMajorService` cho `LoginController` (Đăng ký + OTP), `ProfileController` (Google onboarding) và `UsersController` (Admin Create/Edit).
  - Khóa read-only trên UI và chặn ghi đè ở server (`ProfileController`) đối với `FullName`, `StudentCode`, `MajorId` cho sinh viên sau khi hoàn tất đăng ký; cho phép sinh viên đổi `Email`, `Phone`, `Password` (kiểm tra trùng email + cập nhật cookie).
  - Tách tab & trang `/Users/Pending` (`Views/Users/Pending.cshtml`) cho `Pending` / `Rejected` (Phê duyệt, Từ chối, Sửa, Xóa đơn); `/Users` chỉ hiển thị `Active` / `Inactive` (Khóa / Mở khóa).
  - Thêm `RejectedUserCleanupService` (`BackgroundService`) chạy nền tự xóa `Pending` / `Rejected` quá 7 ngày, tuyệt đối không chạm vào `Active` / `Inactive`; cập nhật 3 trạng thái riêng trên `Views/Login/AccountStatus.cshtml`.
- Kết quả: 397/397 unit test xanh, 14/14 kịch bản HTTP E2E trên `http://localhost:5080` đạt 100%, cập nhật PR #14 chờ review.

## 2026-12-08 (Giao diện sổ tay lò xo lật trang 60fps & 2 linh vật bò)
- Làm gì: thiết kế lại trang Đăng nhập / Đăng ký (`Views/Login/Auth.cshtml`) theo phong cách sổ tay lò xo mở đôi với hiệu ứng lật góc chéo mượt 60fps và 2 linh vật bò chibi khác biểu cảm cho từng mặt.
- Làm thế nào:
  - Dựng bố cục sổ tay lò xo (`book-cover`, xấp giấy xếp lớp, dải ruy-băng, 11 vòng lò xo kim loại, nền xanh bạc hà kèm nét vẽ minh họa).
  - Cài hiệu ứng lật góc chéo bằng Canvas (`#curlCanvas`) kết hợp `clip-path` động (hỗ trợ cả bấm nút lẫn kéo tay) để giữ nguyên nội dung sắc nét, không ẩn chữ, không ngược chữ.
  - Thêm 2 ảnh PNG tách nền trong suốt: `SIMS/wwwroot/images/sims-cow-mascot.png` (bò nháy mắt ôm sách cho mặt Đăng nhập) và `SIMS/wwwroot/images/sims-cow-wave.png` (bò mắt mở to vẫy tay cầm bút chì cho mặt Đăng ký).
- Kết quả: `dotnet build` 0 lỗi, kiểm tra thực tế trên `http://localhost:5080/Login` đạt HTTP 200 cho cả trang và 2 ảnh linh vật, mở PR chờ review.
