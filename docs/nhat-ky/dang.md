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
