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
