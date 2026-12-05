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
    public DbSet<StudentNotification> StudentNotifications => Set<StudentNotification>();
    public DbSet<AssignmentNotificationEvent> AssignmentNotificationEvents => Set<AssignmentNotificationEvent>();
    public DbSet<AssignmentNotificationRecipient> AssignmentNotificationRecipients => Set<AssignmentNotificationRecipient>();
    public DbSet<AssignmentDeadlineReminder> AssignmentDeadlineReminders => Set<AssignmentDeadlineReminder>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<AnnouncementRecipient> AnnouncementRecipients => Set<AnnouncementRecipient>();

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
            session.ToTable("class_sessions", table => table.HasCheckConstraint("CK_class_sessions_Schedule",
                "([SlotNumber] IS NULL AND [StartTime] IS NULL AND [EndTime] IS NULL) OR ([SlotNumber] IS NOT NULL AND [SlotNumber] BETWEEN 1 AND 6 AND [StartTime] IS NOT NULL AND [EndTime] IS NOT NULL AND [StartTime] < [EndTime])"));
            session.HasKey(s => s.SessionId);
            session.Property(s => s.Room).HasMaxLength(50);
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

        modelBuilder.Entity<AssignmentNotificationEvent>(notificationEvent =>
        {
            notificationEvent.ToTable("assignment_notification_events", table => table.HasCheckConstraint("CK_assignment_notification_events_Deadline", "[DueAt] > [CreatedAt]"));
            notificationEvent.HasKey(item => item.EventId);
            notificationEvent.Property(item => item.EventId).ValueGeneratedNever();
            notificationEvent.Property(item => item.Title).HasMaxLength(500).IsRequired();
            notificationEvent.HasIndex(item => item.AssignmentId).IsUnique();
            notificationEvent.HasOne<Assignment>().WithMany().HasForeignKey(item => item.AssignmentId).OnDelete(DeleteBehavior.Restrict);
            notificationEvent.HasOne<ClassRoom>().WithMany().HasForeignKey(item => item.ClassRoomId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<AssignmentNotificationRecipient>(recipient =>
        {
            recipient.ToTable("assignment_notification_recipients");
            recipient.HasKey(item => new { item.EventId, item.StudentId });
            recipient.HasOne<AssignmentNotificationEvent>().WithMany().HasForeignKey(item => item.EventId).OnDelete(DeleteBehavior.Restrict);
            recipient.HasOne<User>().WithMany().HasForeignKey(item => item.StudentId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StudentNotification>(notification =>
        {
            notification.ToTable("student_notifications", table => table.HasCheckConstraint("CK_student_notifications_Kind",
                "([Kind] COLLATE Latin1_General_100_BIN2 IN (N'AssignmentCreated', N'DeadlineReminder', N'DeadlineReminder24Hours', N'DeadlineReminder2Hours')) AND DATALENGTH([Kind]) = 2 * LEN([Kind])"));
            notification.HasKey(item => item.NotificationId);
            notification.Property(item => item.Kind).HasConversion<string>().HasMaxLength(32);
            notification.Property(item => item.Title).HasMaxLength(500).IsRequired();
            notification.HasIndex(item => new { item.EventId, item.Kind, item.StudentId }).IsUnique();
            notification.HasIndex(item => new { item.StudentId, item.CreatedAt, item.NotificationId }).IsDescending(false, true, true);
            notification.HasIndex(item => new { item.StudentId, item.ReadAt });
            notification.HasOne<User>().WithMany().HasForeignKey(item => item.StudentId).OnDelete(DeleteBehavior.Restrict);
            notification.HasOne<Assignment>().WithMany().HasForeignKey(item => item.AssignmentId).OnDelete(DeleteBehavior.Restrict);
            notification.HasOne<ClassRoom>().WithMany().HasForeignKey(item => item.ClassRoomId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AssignmentDeadlineReminder>(reminder =>
        {
            reminder.ToTable("assignment_deadline_reminders", table =>
            {
                table.HasCheckConstraint("CK_assignment_deadline_reminders_Kind",
                    "[Kind] COLLATE Latin1_General_100_BIN2 IN (N'DeadlineReminder24Hours', N'DeadlineReminder2Hours') AND DATALENGTH([Kind]) = 2 * LEN([Kind])");
                table.HasCheckConstraint("CK_assignment_deadline_reminders_Status",
                    "[Status] COLLATE Latin1_General_100_BIN2 IN (N'Pending', N'Sent', N'Cancelled', N'Skipped') AND DATALENGTH([Status]) = 2 * LEN([Status])");
                table.HasCheckConstraint("CK_assignment_deadline_reminders_NotifyAt",
                    "([Kind] = N'DeadlineReminder24Hours' AND [NotifyAt] = DATEADD(hour, -24, [DueAt])) OR ([Kind] = N'DeadlineReminder2Hours' AND [NotifyAt] = DATEADD(hour, -2, [DueAt]))");
            });
            reminder.HasKey(item => item.ReminderId);
            reminder.Property(item => item.ReminderId).ValueGeneratedNever();
            reminder.Property(item => item.Kind).HasConversion<string>().HasMaxLength(32);
            reminder.Property(item => item.Status).HasMaxLength(16).IsRequired();
            reminder.HasIndex(item => new { item.SourceEventId, item.DueAt, item.Kind }).IsUnique();
            reminder.HasIndex(item => new { item.Status, item.NotifyAt });
        });

        modelBuilder.Entity<Announcement>(message =>
        {
            message.ToTable("announcements", table => table.HasCheckConstraint("CK_announcements_Audience",
                "([Audience] COLLATE Latin1_General_100_BIN2 = N'School' AND DATALENGTH([Audience]) = 12 AND [ClassId] IS NULL AND [MajorId] IS NULL) OR ([Audience] COLLATE Latin1_General_100_BIN2 = N'Class' AND DATALENGTH([Audience]) = 10 AND [ClassId] IS NOT NULL AND [MajorId] IS NULL) OR ([Audience] COLLATE Latin1_General_100_BIN2 = N'Major' AND DATALENGTH([Audience]) = 10 AND [MajorId] IS NOT NULL AND [ClassId] IS NULL)"));
            message.HasKey(item => item.AnnouncementId);
            message.Property(item => item.AnnouncementId).ValueGeneratedNever();
            message.Property(item => item.SenderName).HasMaxLength(255).IsRequired();
            message.Property(item => item.Title).HasMaxLength(500).IsRequired();
            message.Property(item => item.Body).HasMaxLength(4000).IsRequired();
            message.Property(item => item.Audience).HasMaxLength(16).IsRequired();
            message.Property(item => item.AudienceLabel).HasMaxLength(500).IsRequired();
            message.HasOne<User>().WithMany().HasForeignKey(item => item.SenderId).OnDelete(DeleteBehavior.Restrict);
            message.HasOne<ClassRoom>().WithMany().HasForeignKey(item => item.ClassId).OnDelete(DeleteBehavior.Restrict);
            message.HasOne<Major>().WithMany().HasForeignKey(item => item.MajorId).OnDelete(DeleteBehavior.Restrict);
            message.HasIndex(item => new { item.SenderId, item.CreatedAt });
        });
        modelBuilder.Entity<AnnouncementRecipient>(recipient =>
        {
            recipient.ToTable("announcement_recipients");
            recipient.HasKey(item => new { item.AnnouncementId, item.StudentId });
            recipient.HasOne<Announcement>().WithMany().HasForeignKey(item => item.AnnouncementId).OnDelete(DeleteBehavior.Restrict);
            recipient.HasOne<User>().WithMany().HasForeignKey(item => item.StudentId).OnDelete(DeleteBehavior.Restrict);
            recipient.HasIndex(item => new { item.StudentId, item.ReadAt });
        });

        modelBuilder.Entity<Attendance>(attendance =>
        {
            attendance.ToTable("attendances", table => table.HasCheckConstraint("CK_attendances_Status",
                "[Status] COLLATE Latin1_General_100_BIN2 IN (N'P', N'A', N'L') AND DATALENGTH([Status]) = 2"));
            attendance.HasKey(a => a.AttendanceId);
            attendance.HasIndex(a => new { a.ClassSessionId, a.UserId }).IsUnique();
            attendance.Property(a => a.Status).HasMaxLength(1).IsRequired();
            attendance.Property(a => a.Note).HasMaxLength(500);
            attendance.HasOne<ClassSession>().WithMany().HasForeignKey(a => a.ClassSessionId).OnDelete(DeleteBehavior.Restrict);
            attendance.HasOne<User>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
