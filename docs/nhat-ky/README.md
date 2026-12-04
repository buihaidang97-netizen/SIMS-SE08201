# Nhật ký cá nhân

Mỗi người giữ 1 file ở đây (`dang.md`, `thang.md`, `hieu.md`, `ngoc.md`).
Mỗi buổi ngồi làm, thêm 1 mục ở **trên cùng** (mới nhất lên đầu), 2–4 dòng:

- **Làm gì:** hàm / chức năng / màn hình nào.
- **Làm như thế nào:** cách xử lý, quy tắc chính, đụng file nào.
- **Vướng / còn lại:** chỗ chưa xong hoặc chưa chắc.

Đây là bằng chứng đóng góp khi thầy hỏi "phần này em làm thế nào", và giúp người
review nắm nhanh. Ghi commit nào liên quan thì dán mã commit ngắn vào cho dễ tra.

Mẫu một mục:

```markdown
## 2026-12-05
- Làm gì: EnrollmentService.EnrollAsync + EnrollmentRepository.
- Làm thế nào: kiểm tra tổng tín chỉ <= 24, chặn trùng lớp (unique user_id+class_id),
  trả về enum EnrollmentResult thay vì ném exception.
- Vướng: chưa chặn lớp đã đủ sĩ số, để buổi sau. (commit a1b2c3d)
```
