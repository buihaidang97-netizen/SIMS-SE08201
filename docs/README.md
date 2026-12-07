# SIMS – Student Information Management System (Nhóm 4 người)

Bộ tài liệu kế hoạch cho đồ án **Unit 20 – Applied Programming and Design Principles (ASM2)**: xây dựng ứng dụng **SIMS** bằng **ASP.NET Core MVC**, đúng cấu trúc giảng viên hướng dẫn
(tham khảo: `thanhtrieut3h/SE08201-SIMS-ASP-NET`), nghiệp vụ lấy từ dự án LMS của nhóm.

> **Trạng thái 2026-12-06:** bảy màn Ngọc, Observer SQL/worker hai mốc và dữ liệu mẫu tháng12/2026 đã có. **Hướng dẫn/helper test chung đã hoàn thành**, xem tài liệu17; full solution **308/308 test đạt** (163 SQL,145 không phụ thuộc SQL), có TRX và coverage, không fail/skip/cảnh báo. Demo RAM được kiểm tra riêng; 68 kiểm tra browser thuộc lượt đổi ngày trước đó. Đã dọn hướng dẫn cũ về SDK/DI/schema, bỏ chỉ dẫn xóa database và chuẩn bị staging/nội dung commit, xem tài liệu18. Theo yêu cầu người dùng: chưa ghép module Hiếu/Thắng, chưa nghiệm thu tích hợp toàn nhóm và không push. Báo cáo P6/M4/D2 là việc riêng còn lại.

> **Sau pull Auth mới:** nhánh Ngọc đã fast-forward tới `e8a9f23` của origin/main, giữ phần Ngọc chưa commit. Ghép DI/config/test UserService của cả hai bên, cập nhật host/form kiểm thử theo Login.Email/Login.Password; test không gửi email hoặc gọi Firebase. Build Release0 lỗi/cảnh báo; full solution **322/322 đạt**,0 fail/skip (bao gồm14 ca mới từ main). Mốc308/coverage ở trên thuộc lần bàn giao helper trước pull. Chưa chạy lại UI hoặc khởi động lại ứng dụng Debug đang mở; chưa push.

> **Bàn giao đợt2–7:** các đoạn trên là mốc lịch sử. Nhánh `feat/ngoc-attendance-notifications` hiện chứa đủ phần còn lại, nối sau PR#2 để review mà không lặp gói helper. Bản đủ đạt **325/325 test** (166 SQL,159 không SQL), có coverage và snapshot mới; thêm3ca hồi quy cho lỗi SQL bọc sâu. Demo RAM kiểm tra riêng. Người dùng đã yêu cầu push toàn bộ phần còn lại lên nhánh Ngọc; không tự merge hoặc bật auto-merge. Phạm vi/ba commit và các việc phối hợp còn lại ở tài liệu18. Startup/script không tự đổi dữ liệu của database hiện có.

## Mục lục tài liệu

| File | Nội dung | Ai cần đọc |
|---|---|---|
| [`00_TONG_QUAN_DU_AN.md`](00_TONG_QUAN_DU_AN.md) | **Tổng quan toàn dự án**: giới thiệu, phân công, công nghệ, kiến trúc, trạng thái, DB, cách chạy/test, bản đồ ASM2 | **Cả 4 người (đọc trước)** |
| [`01_KE_HOACH_VA_CAU_TRUC.md`](01_KE_HOACH_VA_CAU_TRUC.md) | Phạm vi, kiến trúc 3 tầng, **cấu trúc thư mục đầy đủ**, mô hình dữ liệu, lịch trình, map tiêu chí P5–D2 | **Cả 4 người** |
| [`02_PHAN_CONG_4_NGUOI.md`](02_PHAN_CONG_4_NGUOI.md) | **Chia việc + chức năng cho từng người**: module, file phải tạo, pattern, test, phần báo cáo | **Cả 4 người** |
| [`03_QUY_UOC_CODE.md`](03_QUY_UOC_CODE.md) | Quy ước đặt tên, quy tắc theo tầng, SOLID, 4 design pattern đặt ở đâu | **Cả 4 người** |
| [`04_QUY_UOC_GIT_GITHUB.md`](04_QUY_UOC_GIT_GITHUB.md) | Luồng Git, đặt tên nhánh, commit, Pull Request, cặp review, **quy ước up GitHub cho từng người** | **Cả 4 người** |
| [`05A_HUONG_DAN_CHI_TIET.md`](05A_HUONG_DAN_CHI_TIET.md) | **Spec đầy đủ + việc từng người**: toàn cảnh chức năng, kiến trúc MVC+3 tầng (có View), **việc chi tiết ĐĂNG/THẮNG/HIẾU/NGỌC**, cách dùng AI không lộ code AI, luồng Git (HIẾU merge) | **Cả 4 người** |
| [`06A_QUY_DINH_GIAO_DIEN.md`](06A_QUY_DINH_GIAO_DIEN.md) | **Quy định giao diện (UI guideline)**: theme V10 emerald, màu, typography, bo góc, component | **Cả 4 người (làm View)** |
| [`05_NGHIEP_VU_DIEM_DANH.md`](05_NGHIEP_VU_DIEM_DANH.md) | Luồng điểm danh, phân quyền, quy tắc lưu P/A/L và tiêu chí nghiệm thu phiên bản đầu | **Ngọc**, Thắng, Đăng |
| [`06_HOP_DONG_DU_LIEU_DIEM_DANH.md`](06_HOP_DONG_DU_LIEU_DIEM_DANH.md) | Dữ liệu đọc/lưu điểm danh, kết quả lỗi, mẫu kiểm thử và các điểm cần thống nhất khi tích hợp | **Ngọc**, Thắng, Đăng |
| [`07_XEM_THU_GIAO_DIEN_DIEM_DANH.md`](07_XEM_THU_GIAO_DIEN_DIEM_DANH.md) | Cách thử màn hình điểm danh bằng dữ liệu mẫu, phạm vi và cách kiểm tra | **Ngọc**, người review |
| [`08_SERVICE_VA_TEST_DIEM_DANH.md`](08_SERVICE_VA_TEST_DIEM_DANH.md) | Service, interface Repository/giao dịch, kết quả unit test và yêu cầu tích hợp database | **Ngọc**, Thắng, Đăng, người review |
| [`09_CONTROLLER_DIEM_DANH_DUNG_SERVICE.md`](09_CONTROLLER_DIEM_DANH_DUNG_SERVICE.md) | Controller gọi Service, ánh xạ lỗi, Razor dùng chung và kiểm thử HTTP | **Ngọc**, người review |
| [`10_OBSERVER_THONG_BAO_BAI_TAP.md`](10_OBSERVER_THONG_BAO_BAI_TAP.md) | Publisher/subscriber, thông báo mới, nhắc hạn thủ công, demo và test | **Ngọc**, Hiếu, Thắng, người review |
| [`11_DIEM_DANH_SQL_SERVER.md`](11_DIEM_DANH_SQL_SERVER.md) | Mapping Entity thật, giao dịch/ràng buộc, schema cũ và kiểm thử điểm danh SQL Server | **Ngọc**, Hiếu, Đăng, người review |
| [`12_THONG_BAO_SQL_VA_HOP_THU_SINH_VIEN.md`](12_THONG_BAO_SQL_VA_HOP_THU_SINH_VIEN.md) | Sink Observer SQL, chống trùng, hộp thư Student, quyền và cập nhật schema | **Ngọc**, Thắng, Đăng, người review |
| [`13_TICH_HOP_THONG_BAO_SAU_KHI_LUU_BAI_TAP.md`](13_TICH_HOP_THONG_BAO_SAU_KHI_LUU_BAI_TAP.md) | Hàm tích hợp sau commit, EventId/roster bền vững, UTC+7, retry và hợp đồng ghép module bài tập | **Ngọc**, Thắng, người review |
| [`14_NHAC_HAN_24_GIO_VA_2_GIO.md`](14_NHAC_HAN_24_GIO_VA_2_GIO.md) | Hai mốc nhắc, lịch SQL, worker, đổi hạn, chống trùng và kiểm thử | **Ngọc**, Thắng, người review |
| [`15_BAY_MAN_NGOC_THEO_PROTOTYPE.md`](15_BAY_MAN_NGOC_THEO_PROTOTYPE.md) | Bảy màn, lịch sử/thời khóa biểu Student, thông báo Teacher/Admin, nâng cấp schema và cách tự test | **Ngọc**, cả nhóm, người review |
| [`16_KIEM_THU_CAC_LUONG_SQL_SERVER.md`](16_KIEM_THU_CAC_LUONG_SQL_SERVER.md) | Kết quả QA 278 test/63 Chrome, luồng SQL/HTTP thật và đối chiếu bảo toàn database SIMS | **Ngọc**, cả nhóm, người review |
| [`17_HUONG_DAN_KIEM_THU_CHUNG.md`](17_HUONG_DAN_KIEM_THU_CHUNG.md) | Lệnh chạy/lọc test, helper InMemory, SQL GUID riêng, cách thêm test và lưu TRX/coverage | **Cả nhóm** |
| [`18_CHUAN_BI_COMMIT.md`](18_CHUAN_BI_COMMIT.md) | Phạm vi staging, thay đổi file chung/schema, kết quả rà soát và nội dung commit chuẩn bị | **Ngọc**, người review |
| [`19_SEED_DU_LIEU_THANH_VIEN.md`](19_SEED_DU_LIEU_THANH_VIEN.md) | Mỗi người 1 file `ISeeder` để thêm dữ liệu demo, tự chạy khi khởi động app, không cần xóa DB | **Cả nhóm** |
| [`20_BAI_TAP_CHAM_DIEM_BAO_CAO.md`](20_BAI_TAP_CHAM_DIEM_BAO_CAO.md) | Bài tập tự luận/quiz, nộp bài, chấm điểm (Strategy), báo cáo CSV/PDF (Factory), học liệu: màn hình, quy tắc, schema, cách test | **Thắng**, cả nhóm, người review |
| [`tools/AttendanceDemo/README.md`](../tools/AttendanceDemo/README.md) | Chạy demo local lưu trong bộ nhớ, dữ liệu mẫu và cách kiểm tra bằng .NET 10 | **Ngọc**, người review |

## Tóm tắt nhanh

- **Công nghệ:** ASP.NET Core MVC (.NET 10), Entity Framework Core 10, Razor Views, xUnit (test).
- **Kiến trúc:** `Controller → Service (+Interface) → Repository (+Interface) → DbContext → Entities` + Dependency Injection trong `Program.cs`.
- **Database:** **SQL Server LocalDB** (giống hệt thầy; cài kèm Visual Studio). **EF Migrations** tạo schema (`db.Database.Migrate()` lúc khởi động), rồi `DbSeeder` nạp **dữ liệu mẫu** – xem [`01`](01_KE_HOACH_VA_CAU_TRUC.md#database).
- **Nhóm:** 4 người, chia theo **lát cắt chức năng** (mỗi người làm trọn Controller→Service→Repository→View→Test cho module của mình), dùng chung phần nền.
- **Repo:** 1 repo GitHub chung, nhánh `main` được bảo vệ, mọi thay đổi vào `main` qua **Pull Request có review**.

## Thứ tự triển khai (quan trọng)

1. **ĐĂNG** dựng **phần nền** trước (solution, DbContext, entity chung, `Program.cs`, Auth/Login, Layout) → push `main`.
2. 3 người còn lại `git pull` phần nền rồi mới bắt đầu module của mình trên nhánh riêng.
3. Mỗi người làm xong 1 chức năng → mở PR → được 1 người review → merge vào `main`.
4. **NGỌC** dựng project test chung; mỗi người tự viết test cho module của mình.

## Điền thông tin nhóm

Đã gán sẵn 4 thành viên: **ĐĂNG / THẮNG / HIẾU / NGỌC**. Chỉ cần điền thêm **mã sinh viên** + **GitHub username** và dán **link repo** vào bảng ở file [`04`](04_QUY_UOC_GIT_GITHUB.md). Vai trò có thể hoán đổi nếu nhóm muốn.
