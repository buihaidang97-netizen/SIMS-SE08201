# Nhật ký – HIẾU (Ngành / Môn / Lớp / Ghi danh)

<!-- Thêm mục mới lên trên cùng. Xem mẫu trong README.md cùng thư mục. -->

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
