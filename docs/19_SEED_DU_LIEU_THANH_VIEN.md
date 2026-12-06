# 19 – Seed dữ liệu demo của từng thành viên

Mỗi người chỉ cần **1 file** để có dữ liệu thử chức năng. Người khác `git pull` rồi chạy app là dữ liệu tự được thêm vào database hiện có, **không cần xóa DB**.

## 1. Cơ chế

```
dotnet run ─► Migrate() ─► DbSeeder (seed gốc, chỉ khi DB trống)
                        └─► SeederRunner (chỉ Development) ─► mọi class ISeeder, theo Order
```

| Thành phần | Vị trí | Ghi chú |
|---|---|---|
| `ISeeder` | `SIMS/SimsDB/Seed/ISeeder.cs` | `Order` + `Seed(SimsDbContext db)` |
| `SeederRunner` | `SIMS/SimsDB/Seed/SeederRunner.cs` | Tự tìm bằng reflection; seeder lỗi chỉ ghi log, app vẫn chạy |
| File của từng người | `SIMS/SimsDB/Seed/Members/<Ten>Seeder.cs` | Ví dụ mẫu: `HieuSeeder.cs` |

Dữ liệu được thêm khi **chạy app**, không phải lúc build. Test tự động không dùng cơ chế này.

## 2. Thêm dữ liệu của bạn

1. Tạo `SIMS/SimsDB/Seed/Members/<Ten>Seeder.cs`:
   ```csharp
   namespace SIMS.SimsDB.Seed.Members;

   public class ThangSeeder : ISeeder
   {
       public int Order => 200;

       public void Seed(SimsDbContext db)
       {
           if (!db.Xxx.Any(x => x.Code == "T-001"))   // có rồi thì bỏ qua
           {
               db.Xxx.Add(new Xxx { Code = "T-001", /* ... */ });
               db.SaveChanges();
           }
       }
   }
   ```
2. Chạy app → kiểm tra dữ liệu → commit file đó (`feat: them du lieu demo ...`).
3. Lần sau cần thêm: sửa **chính file đó**, thêm dòng "chưa có thì thêm".

Không cần sửa `Program.cs`, không đăng ký DI, không migration.

## 3. Quy tắc bắt buộc

| Quy tắc | Lý do |
|---|---|
| **Idempotent**: kiểm tra theo khóa tự nhiên (Code, Email), không theo Id | Seeder chạy mỗi lần khởi động app |
| Mỗi người **1 file riêng**, không sửa file người khác | Tránh conflict |
| `Order`: **Hiếu 100 · Thắng 200 · Ngọc 300 · Đăng 400** | Dữ liệu cha trước: Ngành → Môn → Lớp → Bài tập → Điểm danh |
| Mã demo có **tiền tố riêng**: `H-`, `T-`, `N-`, `D-` | Không trùng mã của nhau và của `DbSeeder` |
| Dữ liệu phụ thuộc người khác: tìm theo Code, **không thấy thì `return`** | Không lỗi khi người kia chưa có seeder |
| Chỉ **thêm**, không sửa/xóa dữ liệu có sẵn | Muốn đổi dữ liệu cũ thì tạo lại DB |
| Tôn trọng ràng buộc nghiệp vụ (unique, FK, `majors_subjects` khớp `Subject.MajorId`) | Dữ liệu demo phải hợp lệ như nhập từ màn hình |
| Nên có 1 unit test chạy seeder 2 lần không trùng (mẫu: `SIMS.Tests/Unit/SeederRunnerTests.cs`) | Bắt lỗi trước khi cả nhóm pull |

## 4. Khi nào cần thêm việc khác

| Trường hợp | Cần làm |
|---|---|
| Bảng/cột mới chưa có | Tạo migration trước, seed sau |
| Muốn sửa/xóa dữ liệu đã seed | Tạo lại DB (`dotnet ef database drop --project SIMS --force`, rồi chạy app) |
| Seeder lỗi | Xem log console: `Seeder <Tên> lỗi, bỏ qua và chạy tiếp` |
