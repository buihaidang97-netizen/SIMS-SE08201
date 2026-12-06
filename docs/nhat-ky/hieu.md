# Nhật ký – HIẾU (Ngành / Môn / Lớp / Ghi danh)

<!-- Thêm mục mới lên trên cùng. Xem mẫu trong README.md cùng thư mục. -->

## 2026-12-07
- Làm gì: Quản lý Chuyên ngành cho Admin (nhánh `feat/hieu-major-management`): `MajorRepository`, `MajorService`, `Admin/MajorController`, Views/Major (danh sách, thêm, sửa, xóa) theo màn `admin-majors`/`admin-major-form` của prototype.
- Làm thế nào: Service chuẩn hóa mã (trim + in hoa), chặn mã trùng (khi sửa bỏ qua chính nó), chặn xóa ngành còn môn/SV/lớp/thông báo tham chiếu (FK Restrict) và trả `MajorResult` thay vì ném lỗi. Danh sách đếm số môn và số SV (chỉ role STUDENT). Đụng file chung: thêm 2 dòng DI trong `Program.cs`, đổi link menu trong `_Layout.cshtml`, bỏ placeholder `ModulesController.Majors()`. (34693fb → 68e9cae)
- Test: 10 test `MajorServiceTests` + 1 test phân quyền; cả bộ 336/336 xanh. Đã thử app: danh sách 15 ngành, mã trùng, bỏ trống tên, xóa ngành đang dùng bị chặn, Student/khách bị chặn.
- Vướng / còn lại: chưa làm Môn học (nhánh riêng, sẽ cần chọn ngành từ module này).
