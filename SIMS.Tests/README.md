# SIMS.Tests

Hướng dẫn chạy, dùng helper và thêm test: [Hướng dẫn kiểm thử chung — đợt 1](../docs/17_HUONG_DAN_KIEM_THU_CHUNG.md).

Từ thư mục chứa `SIMS.slnx`, chạy:

```powershell
dotnet restore SIMS.slnx
dotnet test SIMS.slnx -c Release --no-restore
```

Đợt 1 thêm `Helpers/InMemoryTestDatabase.cs`, hai test cách ly/chia sẻ dữ liệu và áp dụng helper cho UserServiceTests có sẵn. Giữ các test Auth/OTP/Authorization đã có trên main.

Các test hiện tại của nhánh dùng dữ liệu RAM, không cần khởi động web app, SMTP, Firebase hoặc SQL Server. Không chạy Seeder hoặc thao tác trên database SIMS. Test SQL/HTTP của các chức năng điểm danh/thông báo sẽ đi cùng các đợt tương ứng.
