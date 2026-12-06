using System.Reflection;

namespace SIMS.SimsDB.Seed;

public static class SeederRunner
{
    /// <summary>Tìm mọi class cài ISeeder trong project (có constructor rỗng), sắp theo Order rồi theo tên.</summary>
    public static IReadOnlyList<ISeeder> Discover(Assembly? assembly = null) =>
        (assembly ?? typeof(SeederRunner).Assembly).GetTypes()
            .Where(t => typeof(ISeeder).IsAssignableFrom(t)
                        && t is { IsClass: true, IsAbstract: false }
                        && t.GetConstructor(Type.EmptyTypes) != null)
            .Select(t => (ISeeder)Activator.CreateInstance(t)!)
            .OrderBy(s => s.Order)
            .ThenBy(s => s.GetType().Name, StringComparer.Ordinal)
            .ToList();

    /// <summary>
    /// Chạy lần lượt các seeder. Một seeder lỗi chỉ ghi log và bỏ phần chưa lưu của nó,
    /// không làm sập app của cả nhóm; các seeder sau vẫn chạy.
    /// </summary>
    public static void RunAll(SimsDbContext db, ILogger logger, IEnumerable<ISeeder>? seeders = null)
    {
        foreach (var seeder in seeders ?? Discover())
        {
            var name = seeder.GetType().Name;
            try
            {
                seeder.Seed(db);
                logger.LogInformation("Seeder {Seeder} (Order {Order}) đã chạy", name, seeder.Order);
            }
            catch (Exception ex)
            {
                db.ChangeTracker.Clear();
                logger.LogError(ex, "Seeder {Seeder} lỗi, bỏ qua và chạy tiếp", name);
            }
        }
    }
}
