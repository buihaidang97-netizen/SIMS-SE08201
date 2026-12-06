# Nhật ký – HIẾU (Ngành / Môn / Lớp / Ghi danh)

<!-- Thêm mục mới lên trên cùng. Xem mẫu trong README.md cùng thư mục. -->

## 2026-12-07 (seed dữ liệu thành viên)
- Làm gì: hạ tầng seed theo thành viên (nhánh `chore/hieu-seeder-framework`): `ISeeder`, `SeederRunner`, `HieuSeeder` mẫu, tài liệu 19.
- Làm thế nào: `SeederRunner` tìm mọi class `ISeeder` bằng reflection, chạy theo `Order` sau `DbSeeder` (chỉ Development); seeder lỗi chỉ ghi log. `HieuSeeder` thêm ngành `H-SE`, `H-AI` và 5 môn có chuỗi tiên quyết, kiểm tra theo Code nên chạy lại không trùng. Đụng `Program.cs`: thêm 3 dòng sau `DbSeeder.Seed`. (4916a3e → 14e1a82)
- Test: 5 test `SeederRunnerTests`; chạy app 2 lần trên DB tạm: lần 2 không thêm bản ghi nào.
- Vướng / còn lại: cần cả nhóm đồng ý quy ước Order/tiền tố trong tài liệu 19.
