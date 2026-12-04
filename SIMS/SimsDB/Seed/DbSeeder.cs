using SIMS.SimsDB.Entities;

namespace SIMS.SimsDB.Seed;

public static class DbSeeder
{
    public static void Seed(SimsDbContext db)
    {
        db.Database.EnsureCreated();
        if (db.Users.Any()) return;

        var password = BCrypt.Net.BCrypt.HashPassword("123456");

        db.Users.AddRange(
            new User { Email = "admin@sims.edu", FullName = "Nguyen Van Admin", Role = Roles.Admin, HashPassword = password },
            new User { Email = "teacher@sims.edu", FullName = "Tran Thi Teacher", Role = Roles.Teacher, HashPassword = password },
            new User { Email = "an@sims.edu", FullName = "Le Van An", Role = Roles.Student, StudentCode = "BH00001", HashPassword = password },
            new User { Email = "binh@sims.edu", FullName = "Pham Thi Binh", Role = Roles.Student, StudentCode = "BH00002", HashPassword = password }
        );
        db.SaveChanges();
    }
}
