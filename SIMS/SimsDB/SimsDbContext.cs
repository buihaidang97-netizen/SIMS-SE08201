using Microsoft.EntityFrameworkCore;
using SIMS.SimsDB.Entities;

namespace SIMS.SimsDB;

public class SimsDbContext : DbContext
{
    public SimsDbContext(DbContextOptions<SimsDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(user =>
        {
            user.ToTable("users");
            user.HasKey(u => u.UserId);
            user.HasIndex(u => u.Email).IsUnique();
            user.HasIndex(u => u.StudentCode).IsUnique();
            user.Property(u => u.Role).HasMaxLength(20);
            user.Property(u => u.Email).HasMaxLength(255);
        });
    }
}
