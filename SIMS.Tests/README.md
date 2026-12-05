# SIMS.Tests

Hướng dẫn đầy đủ, helper InMemory/SQL, cách thêm test và lưu TRX/coverage: [Hướng dẫn kiểm thử chung](../docs/17_HUONG_DAN_KIEM_THU_CHUNG.md).

Từ thư mục chứa `SIMS.slnx`, sau khi restore package:

```powershell
dotnet test SIMS.slnx -c Release --no-restore
```

Máy không có SQL Server có thể chạy nhóm không phụ thuộc SQL:

```powershell
dotnet test SIMS.Tests/SIMS.Tests.csproj -c Release --no-restore --filter 'Category!=SqlServer'
```

`Helpers/InMemoryTestDatabase.cs` tạo database RAM riêng từng kịch bản. Test SQL dùng `Fakes/AttendanceSqlServerFixture.cs`, luôn tạo database GUID riêng; không dùng hoặc xóa database SIMS.
