# SIMS – Student Information Management System (Nhóm 4 người)

Bộ tài liệu kế hoạch cho đồ án **Unit 20 – Applied Programming and Design Principles (ASM2)**: xây dựng ứng dụng **SIMS** bằng **ASP.NET Core MVC**, đúng cấu trúc giảng viên hướng dẫn
(tham khảo: `thanhtrieut3h/SE08201-SIMS-ASP-NET`), nghiệp vụ lấy từ dự án LMS của nhóm.

> **Trạng thái nhánh đợt1:** đã có Auth/OTP/Firebase/Profile từ main. Đợt này bổ sung helper InMemory dùng chung, áp dụng vào UserServiceTests và hướng dẫn chạy/thêm test; xem tài liệu17. Các phần điểm danh, lịch học và thông báo của Ngọc được tách vào các nhánh sau, không nằm trong gói này.

## Mục lục tài liệu

| File | Nội dung | Ai cần đọc |
|---|---|---|
| [`01_KE_HOACH_VA_CAU_TRUC.md`](01_KE_HOACH_VA_CAU_TRUC.md) | Phạm vi, kiến trúc 3 tầng, **cấu trúc thư mục đầy đủ**, mô hình dữ liệu, lịch trình, map tiêu chí P5–D2 | **Cả 4 người** |
| [`02_PHAN_CONG_4_NGUOI.md`](02_PHAN_CONG_4_NGUOI.md) | **Chia việc + chức năng cho từng người**: module, file phải tạo, pattern, test, phần báo cáo | **Cả 4 người** |
| [`03_QUY_UOC_CODE.md`](03_QUY_UOC_CODE.md) | Quy ước đặt tên, quy tắc theo tầng, SOLID, 4 design pattern đặt ở đâu | **Cả 4 người** |
| [`04_QUY_UOC_GIT_GITHUB.md`](04_QUY_UOC_GIT_GITHUB.md) | Luồng Git, đặt tên nhánh, commit, Pull Request, cặp review, **quy ước up GitHub cho từng người** | **Cả 4 người** |
| [`05_HUONG_DAN_CHI_TIET.md`](05_HUONG_DAN_CHI_TIET.md) | **Spec đầy đủ + việc từng người**: toàn cảnh chức năng, kiến trúc MVC+3 tầng (có View), **việc chi tiết ĐĂNG/THẮNG/HIẾU/NGỌC**, cách dùng AI không lộ code AI, luồng Git (HIẾU merge) | **Cả 4 người** |
| [`17_HUONG_DAN_KIEM_THU_CHUNG.md`](17_HUONG_DAN_KIEM_THU_CHUNG.md) | Hướng dẫn test đợt1, helper InMemory, giới hạn provider, thêm test và lưu TRX/coverage | **Cả nhóm** |

## Tóm tắt nhanh

- **Công nghệ:** ASP.NET Core MVC (.NET 8), Entity Framework Core, Razor Views, xUnit (test).
- **Kiến trúc:** `Controller → Service (+Interface) → Repository (+Interface) → DbContext → Entities` + Dependency Injection trong `Program.cs`.
- **Database:** **SQL Server LocalDB** (giống hệt thầy; cài kèm Visual Studio). `DbSeeder` tự tạo DB + nạp **dữ liệu mẫu 15 bản/bảng** khi chạy app lần đầu – xem [`01`](01_KE_HOACH_VA_CAU_TRUC.md#database).
- **Nhóm:** 4 người, chia theo **lát cắt chức năng** (mỗi người làm trọn Controller→Service→Repository→View→Test cho module của mình), dùng chung phần nền.
- **Repo:** 1 repo GitHub chung, nhánh `main` được bảo vệ, mọi thay đổi vào `main` qua **Pull Request có review**.

## Thứ tự triển khai (quan trọng)

1. **ĐĂNG** dựng **phần nền** trước (solution, DbContext, entity chung, `Program.cs`, Auth/Login, Layout) → push `main`.
2. 3 người còn lại `git pull` phần nền rồi mới bắt đầu module của mình trên nhánh riêng.
3. Mỗi người làm xong 1 chức năng → mở PR → được 1 người review → merge vào `main`.
4. **NGỌC** dựng project test chung; mỗi người tự viết test cho module của mình.

## Điền thông tin nhóm

Đã gán sẵn 4 thành viên: **ĐĂNG / THẮNG / HIẾU / NGỌC**. Chỉ cần điền thêm **mã sinh viên** + **GitHub username** và dán **link repo** vào bảng ở file [`04`](04_QUY_UOC_GIT_GITHUB.md). Vai trò có thể hoán đổi nếu nhóm muốn.
