# 00 – Tổng quan dự án SIMS

Trang tóm tắt toàn bộ dự án: là gì, ai làm gì, công nghệ, kiến trúc, trạng thái hiện tại và cách chạy. Đọc trang này trước, rồi vào các tài liệu chi tiết bên dưới.

---

## 1. Dự án là gì

**SIMS (Student Information Management System)** — hệ quản lý thông tin sinh viên, là đồ án nhóm môn **APDP (Unit 20 – Advanced Programming)**, BTEC HND. Ứng dụng web ASP.NET Core MVC, 3 vai trò: **ADMIN · TEACHER · STUDENT**.

Phạm vi bám theo LMS ở ASM1, **bỏ hoàn toàn phần AI/chatbot**. Chức năng cốt lõi: xác thực & phân quyền, quản lý người dùng, tổ chức đào tạo (ngành/môn/lớp), ghi danh, bài tập–nộp bài–chấm điểm, điểm danh, thông báo, báo cáo.

## 2. Nhóm & phân công

| Thành viên | Module phụ trách | Độ khó | Pattern | Trạng thái |
|---|---|---|---|---|
| **ĐĂNG** | Nền tảng, đăng nhập/đăng ký, quản lý người dùng, hồ sơ cá nhân | — | Adapter | ✅ Xong |
| **HIẾU** | Ngành / Môn / Lớp / **Ghi danh (6 quy tắc)** + merge PR | **Khó nhất** | SRP, OCP | ⏳ Chưa code (đang là màn placeholder) |
| **THẮNG** | Bài tập / Nộp bài / Chấm điểm / Báo cáo / Học liệu | Khó nhì | Strategy, Factory | ✅ Xong trên nhánh `feat/thang-assignment` (chờ review) — xem [`20`](20_BAI_TAP_CHAM_DIEM_BAO_CAO.md) |
| **NGỌC** | Điểm danh, Thông báo, Thời khóa biểu + khung Test | — | Observer | ✅ Xong |

> Chi tiết việc từng người: [`02 – Phân công`](02_PHAN_CONG_4_NGUOI.md) và [`05 – Hướng dẫn chi tiết`](05A_HUONG_DAN_CHI_TIET.md). Tên class/file trong đó là **gợi ý**, tự đặt theo [quy ước](03_QUY_UOC_CODE.md#1-đặt-tên).

## 3. Công nghệ

- **.NET 10** (đồng nhất toàn nhóm — `global.json` ghim SDK 10, `rollForward: latestMajor`).
- **ASP.NET Core MVC** + Razor Views.
- **Entity Framework Core** + **SQL Server LocalDB** (không dùng SQLite).
- **EF Migrations** tạo schema (`db.Database.Migrate()` lúc khởi động), sau đó `DbSeeder` nạp dữ liệu mẫu.
- **Cookie Authentication** + phân quyền theo Role.
- Giao diện: Tailwind, theme "V10" emerald — xem [`06 – Quy định giao diện`](06A_QUY_DINH_GIAO_DIEN.md).
- Test: **xUnit** + EF Core InMemory (hiện **325 test** đều pass).

## 4. Kiến trúc

Mỗi module đi trọn một lát cắt, tách tầng rõ ràng (3-tier + Dependency Injection):

```
Controller  →  Service (+ Interface)  →  Repository (+ Interface)  →  DbContext  →  Entities
   (HTTP)         (nghiệp vụ)               (truy cập dữ liệu EF)        (EF)        (bảng DB)
```

- Controller chỉ điều phối HTTP, không chứa nghiệp vụ.
- Service giữ logic; Repository bọc EF (chính là **Adapter** — xem [`Patterns/Adapter`](../SIMS/Patterns/Adapter/README.md)).
- Phụ thuộc qua **interface** để dễ test & thay thế (DIP).

**4 design pattern (phục vụ tiêu chí M3):**

| Pattern | Dùng ở | Chủ |
|---|---|---|
| **Adapter** | Repository bọc `DbContext` | ĐĂNG |
| **Strategy** | Chấm bài theo loại (Essay/Quiz) | THẮNG (✅ `Patterns/Strategy/`) |
| **Factory** | Xuất báo cáo theo định dạng (CSV/PDF) | THẮNG (✅ `Patterns/Factory/`) |
| **Observer** | Tạo bài tập → bắn thông báo/nhắc hạn | NGỌC ✅ ([`Patterns/Observer`](../SIMS/Patterns/Observer)) |

Báo cáo SOLID đã có: [`SOLID_BAO_CAO.md`](../SOLID_BAO_CAO.md).

## 5. Trạng thái hiện tại

**Đã xong**
- Nền tảng + Auth: đăng nhập/đăng ký kèm OTP qua email, đăng nhập Google (Firebase), quên/đặt lại mật khẩu, phân quyền 3 vai trò (ĐĂNG).
- Quản lý người dùng (CRUD + gán vai trò) và hồ sơ cá nhân/đổi mật khẩu (ĐĂNG).
- Điểm danh theo buổi, thời khóa biểu/lịch sử học tập của sinh viên, thông báo thủ công + tự động, Observer, nhắc hạn 24h/2h (NGỌC).
- Khung test chung + 325 unit/integration test.

**Chưa làm (còn placeholder "đang phát triển")**
- HIẾU: Ngành / Môn / Lớp / Ghi danh với 6 quy tắc ghi danh (phần lõi).
- THẮNG: Bài tập / Nộp bài / Chấm điểm (Strategy) / Báo cáo (Factory).

**Vấn đề còn lại cần xử lý** (ghi nhận từ bản rà soát hệ thống của nhóm; lỗi code do owner từng phần tự sửa)

*Nghiêm trọng:*
- `OtpPreview` đang mở ở mọi môi trường — chỉ nên bật khi `IsDevelopment()`.
- Chưa kiểm tra trùng email / `StudentCode` trước khi ghi (Register, OTP, Admin Create/Edit) → unique index chặn, trả lỗi 500.
- Admin xóa user đã có dữ liệu liên quan → lỗi 500 (FK Restrict); nên khóa bằng `Status = Inactive` thay vì xóa.
- `Status` đã thêm vào `User` nhưng chưa dùng ở Login/Provision/Admin UI — tài khoản `Inactive` vẫn đăng nhập được. Quy tắc ghi danh của HIẾU cần trường này.
- Database `SIMS` cũ tạo bằng `EnsureCreated()` phải xóa/đổi tên thì `Migrate()` mới chạy.

*Trung bình:* mật khẩu lưu dạng rõ trong Session khi chờ OTP; lộ email đã đăng ký (user enumeration); chưa khóa đăng nhập sau nhiều lần sai; `ResendOtp` không giới hạn tần suất; cookie không làm mới khi user bị đổi vai trò/khóa; lẫn `DateTime.Now` / `UtcNow` / `DateTimeOffset`.

*Cần thống nhất khi code module:*
- Dữ liệu ngành–môn có 2 nguồn song song (`Subject.MajorId` và bảng `majors_subjects`) — HIẾU chọn một khi làm Ghi danh.
- `class_sessions` giữ cả `SlotNumber/Room` cũ lẫn `SlotId/RoomId` mới (module điểm danh của NGỌC đang dùng).
- `Assignment.MaxScore` / `Submission.Score`: đã đổi sang số thực (`double`) bằng migration `ChangeScoresToDouble` để có điểm lẻ (THẮNG).

## 6. Cơ sở dữ liệu

- **SQL Server LocalDB**, database `SIMS`. Chuỗi kết nối trong `SIMS/appsettings.json`.
- Schema tạo bằng **EF Migration** `InitialCreate` (`SIMS/SimsDB/Migrations/`); một số ràng buộc/bảng bổ sung nằm ở [`tools/sql/`](../tools/sql).
- 21 entity (User, Major, Subject, ClassRoom, ClassSession, Enrollment, Assignment, Submission, Attendance, Announcement, StudentNotification…).
- `DbSeeder` nạp dữ liệu mẫu khi chạy lần đầu. Tài khoản mẫu (mật khẩu `123456`):

| Email | Vai trò |
|---|---|
| admin@sims.edu | ADMIN |
| teacher@sims.edu | TEACHER |
| an@sims.edu (BH00001) | STUDENT |

## 7. Chạy & kiểm thử

```powershell
dotnet run --project SIMS --urls http://localhost:5080
```

Mở http://localhost:5080. Cần **SQL Server LocalDB**; lần đầu chạy sẽ tự tạo DB + nạp dữ liệu mẫu.

```powershell
dotnet test
```

## 8. Bản đồ tiêu chí ASM2

| Tiêu chí | Yêu cầu | Ở đâu |
|---|---|---|
| **P5** | App xử lý dataset lớn theo thiết kế | Toàn bộ app + `DbSeeder` |
| **P6** | Khảo sát các phương pháp test | Báo cáo + `SIMS.Tests` (unit/integration) |
| **P7** | Cài đặt test tự động | Mỗi người viết test cho module mình |
| **M3** | SOLID + clean code + design pattern | `Patterns/` + [`SOLID_BAO_CAO.md`](../SOLID_BAO_CAO.md) |
| **M4** | So sánh công cụ test tự viết vs xUnit | Báo cáo (NGỌC chủ trì) |
| **D2** | Lợi/hại các hình thức test, ví dụ thật | Báo cáo, lấy ví dụ từ test của nhóm |

## 9. Danh mục tài liệu

- [`01`](01_KE_HOACH_VA_CAU_TRUC.md) Kế hoạch & cấu trúc · [`02`](02_PHAN_CONG_4_NGUOI.md) Phân công · [`03`](03_QUY_UOC_CODE.md) Quy ước code · [`04`](04_QUY_UOC_GIT_GITHUB.md) Quy ước Git
- [`05`](05A_HUONG_DAN_CHI_TIET.md) Hướng dẫn chi tiết · [`06`](06A_QUY_DINH_GIAO_DIEN.md) Quy định giao diện
- `05`–`18` (bản điểm danh/thông báo): nghiệp vụ, hợp đồng dữ liệu, Observer, SQL Server, nhắc hạn, kiểm thử — phần NGỌC.
- [`nhat-ky/`](nhat-ky) Nhật ký cá nhân từng người.
