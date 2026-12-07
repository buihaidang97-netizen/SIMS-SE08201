using SIMS.Repositories;
using SIMS.Services;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers;
using Xunit;

namespace SIMS.Tests.Unit;

public class DashboardServiceTests : IDisposable
{
    private readonly InMemoryTestDatabase _database = new();
    private readonly SimsDbContext _db;
    private readonly DashboardService _service;

    public DashboardServiceTests()
    {
        _db = _database.CreateContext();
        _service = new DashboardService(new DashboardRepository(_db));
    }

    [Fact]
    public async Task GetDashboard_Admin_ReturnsCountsAndPendingUsers()
    {
        _db.Majors.Add(new Major { Code = "CNTT", Name = "Cong nghe thong tin" });
        _db.Users.AddRange(
            new User { Email = "admin@sims.edu", FullName = "Admin", Role = Roles.Admin, Status = UserStatuses.Active },
            new User { Email = "locked@sims.edu", FullName = "SV Bi Khoa", Role = Roles.Student, Status = UserStatuses.Inactive, StudentCode = "BH09998" },
            new User { Email = "pending@sims.edu", FullName = "SV Cho Duyet", Role = Roles.Student, Status = UserStatuses.Pending, StudentCode = "BH09999" });
        await _db.SaveChangesAsync();

        var vm = await _service.GetDashboardAsync(1, Roles.Admin, "Admin");

        Assert.Equal(Roles.Admin, vm.Role);
        Assert.Equal(4, vm.Kpis.Count);
        Assert.Equal("2", vm.Kpis[0].Value);
        Assert.Single(vm.PendingUsers);
        Assert.Equal("pending@sims.edu", vm.PendingUsers[0].Email);
    }

    [Fact]
    public async Task GetDashboard_Teacher_ReturnsAssignedClassesAndUpcomingSessions()
    {
        var major = new Major { Code = "SE", Name = "Ky thuat phan mem" };
        _db.Majors.Add(major);
        await _db.SaveChangesAsync();

        var subject = new Subject { Code = "PRN212", Name = "Lap trinh .NET", Credits = 3, MajorId = major.MajorId };
        _db.Subjects.Add(subject);
        var teacher = new User { Email = "gv@sims.edu", FullName = "GV", Role = Roles.Teacher };
        var student = new User { Email = "sv@sims.edu", FullName = "SV", Role = Roles.Student };
        _db.Users.AddRange(teacher, student);
        await _db.SaveChangesAsync();

        var cls = new ClassRoom { Code = "SE08201", SubjectId = subject.SubjectId, TeacherId = teacher.UserId, Capacity = 30, Semester = "Fall2026" };
        _db.ClassRooms.Add(cls);
        await _db.SaveChangesAsync();

        _db.Enrollments.Add(new Enrollment { ClassId = cls.ClassId, UserId = student.UserId, Status = "Active" });
        _db.ClassSessions.Add(new ClassSession { ClassId = cls.ClassId, Date = DateTime.Today.AddDays(1), SlotNumber = 1, Room = "P301" });
        _db.Assignments.Add(new Assignment { ClassId = cls.ClassId, Title = "Lab 1", MaxScore = 10, Deadline = DateTime.Now.AddDays(2) });
        await _db.SaveChangesAsync();

        var vm = await _service.GetDashboardAsync(teacher.UserId, Roles.Teacher, teacher.FullName);

        Assert.Equal(Roles.Teacher, vm.Role);
        Assert.Equal("1", vm.Kpis[0].Value);
        Assert.Equal("1", vm.Kpis[1].Value);
        Assert.Single(vm.UpcomingSessions);
        Assert.Single(vm.UpcomingAssignments);
    }

    [Fact]
    public async Task GetDashboard_StudentWithoutAttendance_HandlesZeroDivisionGracefully()
    {
        var student = new User { Email = "newsv@sims.edu", FullName = "SV Moi", Role = Roles.Student };
        _db.Users.Add(student);
        await _db.SaveChangesAsync();

        var vm = await _service.GetDashboardAsync(student.UserId, Roles.Student, student.FullName);

        Assert.Equal(Roles.Student, vm.Role);
        Assert.Equal("0", vm.Kpis[0].Value);
        Assert.Equal("—", vm.Kpis[1].Value);
        Assert.Empty(vm.UpcomingSessions);
    }

    public void Dispose()
    {
        _db.Dispose();
        _database.Dispose();
    }
}

