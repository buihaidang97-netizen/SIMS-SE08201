using Microsoft.EntityFrameworkCore;
using SIMS.SimsDB.Entities;

namespace SIMS.SimsDB;

public class SimsDbContext : DbContext
{
    public SimsDbContext(DbContextOptions<SimsDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Major> Majors => Set<Major>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<ClassRoom> ClassRooms => Set<ClassRoom>();
    public DbSet<ClassSession> ClassSessions => Set<ClassSession>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<Attendance> Attendances => Set<Attendance>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(user =>
        {
            user.ToTable("users");
            user.HasKey(u => u.UserId);
            user.HasIndex(u => u.Email).IsUnique();
            // StudentCode nullable (admin/teacher khong co) -> unique co dieu kien de SQL Server cho phep nhieu NULL
            user.HasIndex(u => u.StudentCode).IsUnique().HasFilter("[StudentCode] IS NOT NULL");
            user.Property(u => u.Role).HasMaxLength(20);
            user.Property(u => u.Email).HasMaxLength(255);
        });

        modelBuilder.Entity<Major>(major =>
        {
            major.ToTable("majors");
            major.HasKey(m => m.MajorId);
            major.HasIndex(m => m.Code).IsUnique();
        });

        modelBuilder.Entity<Subject>(subject =>
        {
            subject.ToTable("subjects");
            subject.HasKey(s => s.SubjectId);
            subject.HasIndex(s => s.Code).IsUnique();
            subject.HasOne<Major>().WithMany().HasForeignKey(s => s.MajorId).OnDelete(DeleteBehavior.Restrict);
            subject.HasOne<Subject>().WithMany().HasForeignKey(s => s.PrerequisiteId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ClassRoom>(room =>
        {
            room.ToTable("classrooms");
            room.HasKey(c => c.ClassId);
            room.HasIndex(c => c.Code).IsUnique();
            room.HasOne<Subject>().WithMany().HasForeignKey(c => c.SubjectId).OnDelete(DeleteBehavior.Restrict);
            room.HasOne<User>().WithMany().HasForeignKey(c => c.TeacherId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ClassSession>(session =>
        {
            session.ToTable("class_sessions");
            session.HasKey(s => s.SessionId);
            session.HasOne<ClassRoom>().WithMany().HasForeignKey(s => s.ClassId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Enrollment>(enrollment =>
        {
            enrollment.ToTable("enrollments");
            enrollment.HasKey(e => e.EnrollmentId);
            enrollment.HasIndex(e => new { e.UserId, e.ClassId }).IsUnique();
            enrollment.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Restrict);
            enrollment.HasOne<ClassRoom>().WithMany().HasForeignKey(e => e.ClassId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Assignment>(assignment =>
        {
            assignment.ToTable("assignments");
            assignment.HasKey(a => a.AssignmentId);
            assignment.HasOne<ClassRoom>().WithMany().HasForeignKey(a => a.ClassId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Submission>(submission =>
        {
            submission.ToTable("submissions");
            submission.HasKey(s => s.SubmissionId);
            submission.HasOne<Assignment>().WithMany().HasForeignKey(s => s.AssignmentId).OnDelete(DeleteBehavior.Restrict);
            submission.HasOne<User>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Attendance>(attendance =>
        {
            attendance.ToTable("attendances");
            attendance.HasKey(a => a.AttendanceId);
            attendance.HasOne<ClassSession>().WithMany().HasForeignKey(a => a.ClassSessionId).OnDelete(DeleteBehavior.Restrict);
            attendance.HasOne<User>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
