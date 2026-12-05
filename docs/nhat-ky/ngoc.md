# Nhật ký – NGỌC (Điểm danh + Observer + Test)

<!-- Thêm mục mới lên trên cùng. Xem mẫu trong README.md cùng thư mục. -->

## 2026-12-06 — Đợt1: nền tảng test chung

- Làm gì: thêm helper InMemory và hai test cách ly/chia sẻ dữ liệu; áp dụng vào13 test UserService hiện có, giữ các test Auth/OTP/Authorization từ main.
- Làm thế nào: mỗi helper có GUID/root riêng, context cùng kịch bản chia sẻ dữ liệu đã save nhưng tracking độc lập; dọn RAM bằng Dispose/DisposeAsync. Không sửa DI/DbContext/Controller/Seeder của ứng dụng.
- Hướng dẫn và phạm vi: bổ sung docs17, README test và ignore artifact. SQL/HTTP/browser test, bảy màn và báo cáo P6/M4/D2 đi ở các đợt sau; không dùng database SIMS cho test nền tảng.
- Kiểm chứng:21/21 test của nhánh đạt,0fail/skip, build0 lỗi/cảnh báo; có TRX và coverage. Giữ nguyên19ca từ main và thêm2ca helper; thư mục source ứng dụng SIMS không đổi.
