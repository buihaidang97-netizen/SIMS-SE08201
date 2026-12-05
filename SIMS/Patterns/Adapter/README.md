# Adapter — ghi chú (module ĐĂNG)

Module người dùng không tạo thêm lớp Adapter riêng: **`UserRepository` chính là một Adapter**.

- **Thứ cần dùng (Target):** `IUserRepository` — giao diện mà `UserService` phụ thuộc, nói bằng ngôn ngữ nghiệp vụ (`GetByEmailAsync`, `EmailExistsAsync`, `AddAsync`…).
- **Thứ có sẵn (Adaptee):** `SimsDbContext` / `DbSet<User>` của EF Core, nói bằng ngôn ngữ LINQ + `SaveChanges`.
- **Adapter:** `UserRepository` bọc `DbContext` và dịch lời gọi nghiệp vụ thành thao tác EF.

Nhờ vậy `UserService` không biết gì về EF Core; muốn đổi nguồn dữ liệu (Dapper, API, in-memory cho test) chỉ cần viết một `IUserRepository` khác — đúng tinh thần đảo ngược phụ thuộc (DIP) ở M3.

Xem: [`Interfaces/IUserRepository.cs`](../../Interfaces/IUserRepository.cs), [`Repositories/UserRepository.cs`](../../Repositories/UserRepository.cs).
