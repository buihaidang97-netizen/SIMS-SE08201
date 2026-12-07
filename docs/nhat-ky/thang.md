# Nhật ký – THẮNG (Bài tập / Nộp bài / Chấm điểm / Báo cáo)

<!-- Thêm mục mới lên trên cùng. Xem mẫu trong README.md cùng thư mục. -->

## 2026-12-07 (chạy thử trên trình duyệt)
- Làm gì: chạy app local và bấm thử đủ luồng 3 vai trò: GV giao bài tự luận (thang 7.5) và quiz, chấm có vẽ bằng chuột, công bố điểm, xóa bài; SV nộp PDF, làm quiz, xem bảng điểm, tải bài đã chấm; Admin xem 4 tab báo cáo và xuất CSV/PDF; GV đăng, tải, xóa học liệu.
- Sửa 2 lỗi: (1) trang chấm vẽ lệch — khung trang PDF bị flex co lại theo `max-h-[78vh]` nên lớp vẽ lệch tỉ lệ dọc, bản đã chấm bị đẩy nét xuống và nửa dưới trang bị cắt; thêm `shrink-0` cho khung trang trong `grading-canvas.js`. (2) form tạo/sửa bài luôn hiện khung lỗi đỏ trống; ẩn theo lớp `validation-summary-valid`.
- Test: 63/63 test Coursework xanh sau khi sửa.
- Vướng / còn lại: học liệu mẫu từ `DbSeeder` chỉ có đường dẫn, không có file thật nên tải về báo "Không tìm thấy file". Chưa commit/push.

## 2026-12-07 (vẽ chấm bài và xóa bài tập)
- Làm gì: GV vẽ chấm trực tiếp lên bài PDF của SV (vẽ, thẳng, ô vuông, mũi tên, đánh dấu, viết chữ, hoàn tác, xóa hết); SV tải "bài đã chấm" sau khi công bố điểm. GV xóa được bài tập chưa có ai nộp.
- Làm thế nào: pdf.js hiển thị PDF, mỗi trang có lớp canvas; khi lưu điểm gửi ảnh từng trang, server kiểm tra rồi ghép PDF bằng QuestPDF (`AnnotatedPdfBuilder`) vào `GradedCanvasPath`. Xóa bài dọn câu hỏi và dữ liệu thông báo/nhắc hạn trong một transaction rồi xóa file đề. Chi tiết ở [tài liệu 20](../20_BAI_TAP_CHAM_DIEM_BAO_CAO.md).
- Test: thêm 8 unit + 1 SQL Server. Chạy thử app trên DB tạm: nộp PDF, chấm kèm trang vẽ, SV chỉ tải được sau công bố, xóa bài có bài nộp bị chặn, xóa bài chưa nộp thành công.
- Vướng / còn lại: chưa bấm thử vẽ bằng chuột trên trình duyệt thật (tiện ích Chrome chưa kết nối). Chưa commit/push.

## 2026-12-07 (bài tập, nộp bài, chấm điểm, báo cáo, học liệu)
- Làm gì: toàn bộ module trên nhánh `feat/thang-assignment` theo prototype: GV giao bài tự luận/quiz và chấm, SV nộp PDF/làm quiz và xem bảng điểm, Admin/GV xem thống kê có biểu đồ và xuất CSV/PDF, học liệu theo môn. Chi tiết ở [tài liệu 20](../20_BAI_TAP_CHAM_DIEM_BAO_CAO.md).
- Làm thế nào: Strategy `IAssignmentGrader` (`EssayGrader`, `QuizGrader`) do `GradingService` chọn theo `Assignment.Type`; Factory `ReportExporterFactory` tạo exporter CSV/PDF (QuestPDF), định dạng lạ ném `NotSupportedException`. Controller → Service → Repository, file lưu ở `App_Data/uploads` qua `IFileStorage`. Gọi thông báo của Ngọc sau khi bài đã commit; lỗi gửi thì chỉ cảnh báo. Điểm đổi sang `double` bằng migration `ChangeScoresToDouble`; số thực trong form đọc theo InvariantCulture để "7.5" không thành 75. `ThangSeeder` thêm 3 bài `T-` cho lớp CLS01.
- Test: 51 unit (grader, factory, CSV/PDF, quy tắc service, seeder, path traversal) + 2 SQL Server + 1 HTTP render đủ trang 3 vai trò, tất cả xanh. Suite không E2E: 590/591, ca lỗi duy nhất `UpgradeScript_FromOldSchema...` (phần Ngọc) chạy riêng và chạy cả lớp đều xanh — chập chờn khi máy hết RAM.
- Vướng / còn lại: Chưa commit/push, chờ review của ĐĂNG.
