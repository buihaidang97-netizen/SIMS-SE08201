namespace SIMS.SimsDB.Seed;

// Dữ liệu demo bổ sung của từng thành viên (xem docs/19_SEED_DU_LIEU_THANH_VIEN.md).
// Mỗi người 1 class trong Seed/Members/; SeederRunner tự tìm và chạy, không cần sửa Program.cs.
public interface ISeeder
{
    /// <summary>Thứ tự chạy: dữ liệu cha trước dữ liệu con (Hiếu 100, Thắng 200, Ngọc 300, Đăng 400).</summary>
    int Order { get; }

    /// <summary>Bắt buộc idempotent: kiểm tra theo khóa tự nhiên (Code/Email), có rồi thì bỏ qua.</summary>
    void Seed(SimsDbContext db);
}
