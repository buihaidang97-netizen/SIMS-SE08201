using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SIMS.Services;
using SIMS.SimsDB;

namespace SIMS.Tests.Helpers.Hieu;

/// <summary>
/// Chạy toàn bộ Program.cs thật (Migrate + DbSeeder) trên một database SQL Server riêng
/// tên SIMS_HieuTests_&lt;GUID&gt;; database bị xóa khi factory được dispose.
/// Không đụng database SIMS của máy dev.
/// </summary>
public class HieuWebAppFactory : WebApplicationFactory<Program>
{
    private const string DatabasePrefix = "SIMS_HieuTests_";

    public string DatabaseName { get; } = DatabasePrefix + Guid.NewGuid().ToString("N");
    public string ConnectionString { get; }

    public HieuWebAppFactory()
    {
        var builder = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("SIMS_TEST_SQLSERVER")
            ?? @"Server=(localdb)\MSSQLLocalDB;Integrated Security=true;TrustServerCertificate=true")
        {
            InitialCatalog = DatabaseName,
            MultipleActiveResultSets = true,
            ConnectTimeout = 30
        };
        ConnectionString = builder.ConnectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseContentRoot(FindWebProjectDirectory());
        builder.ConfigureServices(services =>
        {
            // Thay DbContext của app bằng DB test riêng.
            // EF Core 9+: cấu hình UseSqlServer gốc nằm ở IDbContextOptionsConfiguration, phải gỡ cả nó.
            services.RemoveAll<IDbContextOptionsConfiguration<SimsDbContext>>();
            services.RemoveAll<DbContextOptions<SimsDbContext>>();
            services.RemoveAll<DbContextOptions>();
            services.AddDbContext<SimsDbContext>(options => options.UseSqlServer(ConnectionString));

            // Worker nhắc hạn của module khác không liên quan tới test của Hiếu.
            var worker = services.Where(d => d.ImplementationType == typeof(DeadlineReminderWorker)).ToList();
            foreach (var descriptor in worker)
                services.Remove(descriptor);
        });
    }

    /// <summary>Context mới trỏ vào DB test để kiểm tra dữ liệu đã commit.</summary>
    public SimsDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<SimsDbContext>().UseSqlServer(ConnectionString).Options);

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await DropDatabaseAsync();
        GC.SuppressFinalize(this);
    }

    private async Task DropDatabaseAsync()
    {
        if (!DatabaseName.StartsWith(DatabasePrefix, StringComparison.Ordinal))
            return; // chốt an toàn: chỉ xóa DB test do factory này tạo

        var master = new SqlConnectionStringBuilder(ConnectionString) { InitialCatalog = "master" };
        SqlConnection.ClearAllPools();
        await using var connection = new SqlConnection(master.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            $"IF DB_ID(N'{DatabaseName}') IS NOT NULL BEGIN " +
            $"ALTER DATABASE [{DatabaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; " +
            $"DROP DATABASE [{DatabaseName}]; END";
        await command.ExecuteNonQueryAsync();
    }

    private static string FindWebProjectDirectory()
    {
        var configured = Environment.GetEnvironmentVariable("SIMS_TEST_CONTENT_ROOT");
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(Path.Combine(configured, "SIMS.csproj")))
            return configured;

        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "SIMS");
            if (File.Exists(Path.Combine(candidate, "SIMS.csproj")))
                return candidate;
        }
        throw new DirectoryNotFoundException("Không tìm thấy thư mục SIMS/. Đặt SIMS_TEST_CONTENT_ROOT.");
    }
}
