using SIMS.Tests.Helpers;

namespace SIMS.Tests.Unit.Majors;

// Lưới an toàn cho MajorRepository.IsInUseAsync: liệt kê cứng các bảng có khóa ngoại tới majors.
// Thêm bảng mới trỏ tới majors mà quên cập nhật IsInUseAsync thì xóa ngành sẽ lỗi FK thay vì trả InUse.
public sealed class MajorInUseCoverageTests
{
    // Phải khớp đúng các bảng được kiểm tra trong MajorRepository.IsInUseAsync.
    private static readonly string[] CoveredByIsInUse =
    [
        "Announcement", "ClassRoom", "MajorSubject", "Subject", "User"
    ];

    [Fact]
    public void EveryForeignKeyToMajor_IsCheckedByIsInUse()
    {
        using var db = new InMemoryTestDatabase();
        using var context = db.CreateContext();

        var referencing = context.Model.GetEntityTypes()
            .SelectMany(e => e.GetForeignKeys())
            .Where(fk => fk.PrincipalEntityType.ClrType.Name == "Major")
            .Select(fk => fk.DeclaringEntityType.ClrType.Name)
            .Distinct()
            .OrderBy(n => n)
            .ToArray();

        Assert.Equal(CoveredByIsInUse, referencing);
    }
}
