# SIMS-SE08201 — Student Information Management System

Đồ án nhóm môn **APDP (Unit 20)**. ASP.NET Core MVC + EF Core, dựng theo cấu trúc
Controller → Service → Repository → DbContext, DB và chức năng bám theo LMS ở ASM1.

## Nhóm & phân công

| Thành viên | Module | Nhánh |
|---|---|---|
| **ĐĂNG** | Nền tảng, đăng nhập, quản lý người dùng (Adapter) | `feat/dang-auth` |
| **THẮNG** | Bài tập / Nộp bài / Chấm điểm / Báo cáo (Strategy + Factory) | `feat/thang-assignment` |
| **HIẾU** | Ngành / Môn / Lớp / Ghi danh + **bấm Merge PR** | `feat/hieu-enrollment` |
| **NGỌC** | Điểm danh (Observer) + khung Test | `feat/ngoc-attendance` |

Chi tiết công việc, quy ước code và Git xem trong [`docs/`](docs/) — **clone về đọc trước khi code**:
- [**Tổng quan dự án**](docs/00_TONG_QUAN_DU_AN.md) — đọc trang này trước
- [Kế hoạch & cấu trúc](docs/01_KE_HOACH_VA_CAU_TRUC.md)
- [Phân công 4 người](docs/02_PHAN_CONG_4_NGUOI.md)
- [Quy ước code](docs/03_QUY_UOC_CODE.md)
- [Quy ước Git & GitHub](docs/04_QUY_UOC_GIT_GITHUB.md) — có quy tắc **giải thích chi tiết việc mình làm** (mục 3.1)
- [Quy định giao diện](docs/06A_QUY_DINH_GIAO_DIEN.md) — theme, màu, typography, bo góc
- [Nhật ký cá nhân](docs/nhat-ky/) — mỗi người ghi mình làm gì, làm thế nào

## Cấu trúc

```
SIMS/                 web (ASP.NET Core MVC)
  Controllers/        Login, Dashboard, Home, Users (Admin)
  Services/           logic nghiệp vụ  (+ Interfaces/)
  Repositories/       truy cập dữ liệu EF (+ Interfaces/)
  Models/             ViewModel
  SimsDB/             Entities / SimsDbContext / Seed
  Views/
SIMS.Tests/           xUnit (UserService...)
```

## Chạy local

Cần **.NET SDK 10** (ghim trong `global.json`, project nhắm `net10.0`, EF Core 10). Tại thư mục gốc repo:

```powershell
dotnet run --project SIMS --urls http://localhost:5080
```

Mở http://localhost:5080. Cần **SQL Server LocalDB** (cài kèm Visual Studio); lần đầu chạy, app áp dụng **EF Migrations** (`Database.Migrate()`) tạo database `SIMS`, rồi `DbSeeder` nạp dữ liệu mẫu **15 bản mỗi bảng**. Tài khoản đăng nhập mẫu (mật khẩu `123456`):

| Email | Vai trò |
|---|---|
| admin@sims.edu | ADMIN |
| teacher@sims.edu | TEACHER |
| an@sims.edu (BH00001) | STUDENT |
| binh@sims.edu (BH00002) | STUDENT |

## Chạy test

```powershell
dotnet test
```
