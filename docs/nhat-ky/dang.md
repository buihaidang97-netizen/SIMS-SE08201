# Nhật ký – ĐĂNG (Nền tảng + Auth)

## 2026-12-04
- Làm gì: dựng nền project SIMS (SIMS web + SIMS.Tests), lớp User + Auth đăng nhập.
- Làm thế nào: Entity User map bảng `users` của LMS; UserRepository/UserService (BCrypt),
  LoginController dùng cookie authentication + claim Role; seed sẵn admin/teacher/student.
  Quản lý người dùng để ở controller `Users` nên view nằm ở `Views/Users/`.
- Vướng: xong nền, 5 test UserService xanh. Tiếp theo: tạo repo + mời 3 người.
