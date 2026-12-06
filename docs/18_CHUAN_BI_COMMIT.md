# Bàn giao đợt 2–7 trên nhánh Ngọc

Nhánh: `feat/ngoc-attendance-notifications`, tiếp nối `feat/ngoc-test-foundation` (PR#2). Người dùng yêu cầu đưa toàn bộ đợt2–7 lên nhánh riêng và không tự merge. PR mới đặt base là nhánh đợt1 để phần helper đã gửi không xuất hiện lặp trong diff; sau khi nhóm merge đợt1, cần cập nhật base/lịch sử của PR tiếp nối cho phù hợp với main.

## 1. Phạm vi

| Đợt | Nội dung |
|---|---|
| 2 | Teacher chọn lớp/buổi, P/A/L, ghi chú, lưu/sửa nguyên tử và kiểm tra quyền/roster |
| 3 | Student xem lịch sử riêng, lọc/tìm kiếm và lịch tuần với metadata ca/giờ/phòng nullable |
| 4 | Sự kiện/người nhận/thông báo bài tập lưu SQL, helper sau commit và hộp thư Student |
| 5 | Hai mốc nhắc24h/2h, subscriber SQL, Service/worker, chống trùng và phục hồi |
| 6 | Teacher gửi theo lớp; Admin theo trường/ngành/lớp và thu hồi; inbox Student ghép hai nguồn |
| 7 | Seeder tháng12/2026 và script bảo trì có guard, không gọi đổi ngày tự động ở startup |

## 2. Ba commit trong gói còn lại

1. Chức năng và test đợt2–6, kèm script bổ sung schema.
2. Dữ liệu mẫu tháng12/2026 và bốn test SQL riêng.
3. Tài liệu, công cụ browser và demo RAM tùy chọn.

Các phần dùng chung Program, DbContext, layout/menu được bàn giao trong commit chức năng để các thành phần phụ thuộc cùng build được. Giữ đăng ký Auth/OTP/Firebase/Profile từ main. Không đưa PROJECT_CONTEXT, Dashboard thay đổi trắng ngoài phạm vi, kết quả test, profile Chrome, database hoặc backup vào Git.

## 3. Kiểm chứng

- Gói chức năng trước đổi ngày: **321/321 test đạt** sau bản sửa nhận diện lỗi SQL bọc sâu;0fail/skip.
- Bản đủ đợt2–7: **325/325 test đạt**,0fail/skip, compile không lỗi/cảnh báo; có TRX, coverage và snapshot MVC từ database test riêng.
- Ba ca SQL hồi quy mới xác nhận lỗi SQL được EF bọc sâu vẫn thành DataConflict/SaveFailed, rollback toàn bộ; lỗi lập trình thuần được truyền ra. Ca lưu đồng thời trên SQL cũng đạt. Không bật retry tự động hoặc đổi chính sách lần lưu sau ghi đè lần trước.
- Demo Observer30/30, Attendance RAM68/68; không cộng vào325 vì có test liên kết cùng mã.
- Browser **68/68 kiểm tra đạt**:48 kiểm tra bảy màn/responsive với snapshot MVC mới và login/GET trên app hiện tại,20 kiểm tra lịch tháng12/lọc lớp trên dữ liệu SIMS thật. Form snapshot không được gửi vào SIMS. Không coi kiểm tra bằng snapshot là đã deploy bản sửa Repository vào app đang chạy.
- Test SQL chỉ dùng `SIMS_AttendanceTests_<GUID>`, có guard trước cleanup. Không chạy script bảo trì hay cập nhật database SIMS khi chuẩn bị gói push.

## 4. Triển khai trên database đã có

Đối chiếu schema và sao lưu trước khi áp dụng script bổ sung trong `tools/sql/` theo tài liệu11–15. Không xóa database khi thiếu cột. Script đổi ngày `MoveSeedDatesToDecember2026.sql` chỉ dùng khi muốn chuyển đúng bộ dữ liệu mẫu, không phải bước bắt buộc để chạy ứng dụng hoặc test.

## 5. Phần phối hợp sau

- Thắng ghép `PublishCreatedAsync` sau khi bài tập được commit/dispose; hiện chưa có lời gọi từ màn tạo bài tập nguồn trong gói này.
- Hiếu nhập ca/giờ/phòng từ module quản lý lịch; dữ liệu thiếu metadata được hiển thị rõ, không gán ca/phòng giả.
- Nghiệm thu tích hợp toàn nhóm và báo cáo P6/M4/D2 là công việc riêng. Test của repo hiện tại không đồng nghĩa các module nguồn đã được ghép.
- Hiếu review → Đăng nghiệm thu → Hiếu merge. Agent không merge/approve hoặc bật auto-merge.
