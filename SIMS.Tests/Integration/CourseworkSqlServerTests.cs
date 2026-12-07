using Microsoft.EntityFrameworkCore;
using SIMS.Models;
using SIMS.Repositories;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Fakes;

namespace SIMS.Tests.Integration;

/// <summary>Chạy truy vấn thật của module bài tập trên SQL Server (collation nhị phân, join trái, transaction).</summary>
[Trait("Category", "SqlServer")]
public sealed class CourseworkSqlServerTests : IClassFixture<AttendanceSqlServerFixture>
{
    private readonly AttendanceSqlServerFixture _fixture;

    public CourseworkSqlServerTests(AttendanceSqlServerFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Repositories_UseExactActiveStatus_AndRejectDuplicateSubmission()
    {
        var data = await _fixture.SeedAsync();
        int assignmentId;
        await using (var db = _fixture.CreateContext())
        {
            // Sinh viên thứ 3 có Status "active" (chữ thường) nên không được tính là đang học.
            var lower = await db.Enrollments.SingleAsync(e => e.ClassId == data.ClassId && e.UserId == data.StudentIds[2]);
            lower.Status = "active";
            await db.SaveChangesAsync();

            var assignment = new Assignment { ClassId = data.ClassId, Title = "Quiz SQL", Type = AssignmentTypes.Quiz, MaxScore = 10, Deadline = new DateTime(2027, 1, 1) };
            await new AssignmentRepository(db).AddAsync(assignment,
                [new Question { Content = "Q", QuestionType = QuestionTypes.MultipleChoice, OptionA = "x", OptionB = "y", CorrectAnswer = "A" }]);
            assignmentId = assignment.AssignmentId;
        }

        await using (var db = _fixture.CreateContext())
        {
            var assignments = new AssignmentRepository(db);
            var submissions = new SubmissionRepository(db);
            var questionId = (await assignments.GetQuestionsAsync(assignmentId)).Single().QuestionId;

            Assert.True(await assignments.IsActiveStudentAsync(data.StudentIds[0], data.ClassId));
            Assert.False(await assignments.IsActiveStudentAsync(data.StudentIds[2], data.ClassId));
            Assert.False(await assignments.IsActiveStudentAsync(data.TeacherId, data.ClassId));
            Assert.Equal(2, (await assignments.GetCountsAsync(assignmentId, data.ClassId)).StudentCount);

            var first = await submissions.TryAddAsync(
                new Submission { AssignmentId = assignmentId, UserId = data.StudentIds[0], Content = "1/1", Score = 10, GradedAt = DateTime.Now },
                [new SubmissionDetail { QuestionId = questionId, SelectedOption = "A" }]);
            var duplicate = await submissions.TryAddAsync(
                new Submission { AssignmentId = assignmentId, UserId = data.StudentIds[0], Content = "lần 2" },
                [new SubmissionDetail { QuestionId = questionId, SelectedOption = "B" }]);

            Assert.True(first);
            Assert.False(duplicate);
        }

        await using (var db = _fixture.CreateContext())
        {
            var submissions = new SubmissionRepository(db);
            var rows = await submissions.GetGradingRowsAsync(assignmentId, data.ClassId);
            var mine = await submissions.ListForStudentAsync(data.StudentIds[0]);
            var droppedView = await submissions.ListForStudentAsync(data.StudentIds[2]);
            var list = await new AssignmentRepository(db).ListAsync(data.TeacherId, new AssignmentFilter { Search = "SQL" });

            Assert.Equal(2, rows.Count);
            Assert.Equal(10, rows.Single(r => r.StudentId == data.StudentIds[0]).Score);
            Assert.Equal(10, Assert.Single(mine).Score);
            Assert.Empty(droppedView);
            Assert.Equal((2, 1, 1), (Assert.Single(list).StudentCount, list[0].SubmittedCount, list[0].GradedCount));
            var detail = Assert.Single(await submissions.GetDetailsAsync(rows.Single(r => r.StudentId == data.StudentIds[0]).SubmissionId!.Value));
            Assert.Equal("A", detail.SelectedOption);
        }
    }

    [Fact]
    public async Task ReportRepository_ScopesGradesToTeacher_AndFiltersByDate()
    {
        var data = await _fixture.SeedAsync();
        await using (var db = _fixture.CreateContext())
        {
            var assignment = new Assignment { ClassId = data.ClassId, Title = "Tự luận", Type = AssignmentTypes.Essay, MaxScore = 100, Deadline = new DateTime(2026, 12, 20) };
            db.Assignments.Add(assignment);
            await db.SaveChangesAsync();
            db.Submissions.Add(new Submission { AssignmentId = assignment.AssignmentId, UserId = data.StudentIds[0], Score = 85, GradedAt = new DateTime(2026, 12, 10, 8, 0, 0) });
            db.Attendances.Add(new Attendance { ClassSessionId = data.SessionId, UserId = data.StudentIds[0], Status = "P" });
            await db.SaveChangesAsync();
        }

        await using (var db = _fixture.CreateContext())
        {
            var reports = new ReportRepository(db);
            var mine = await reports.GetGradeRowsAsync(new ReportFilter { ClassId = data.ClassId }, data.TeacherId);
            var other = await reports.GetGradeRowsAsync(new ReportFilter { ClassId = data.ClassId }, data.OtherTeacherId);
            var sameDay = await reports.GetGradeRowsAsync(new ReportFilter { ClassId = data.ClassId, From = new DateTime(2026, 12, 10), To = new DateTime(2026, 12, 10) }, null);
            var later = await reports.GetGradeRowsAsync(new ReportFilter { ClassId = data.ClassId, From = new DateTime(2026, 12, 11) }, null);
            var attendance = await reports.GetAttendanceRowsAsync(new ReportFilter { ClassId = data.ClassId }, data.TeacherId);
            var options = await reports.GetOptionsAsync(data.TeacherId);
            var courses = await reports.GetCourseRowsAsync(new ReportFilter());
            var users = await reports.GetUserRowsAsync(new ReportFilter());

            Assert.Equal(8.5, Assert.Single(mine).Score10);
            Assert.Empty(other);
            Assert.Single(sameDay);
            Assert.Empty(later);
            Assert.Equal("P", Assert.Single(attendance).Status);
            Assert.Contains(options.Classes, c => c.Id == data.ClassId);
            Assert.Empty(options.Teachers);
            Assert.NotEmpty(courses);
            Assert.NotEmpty(users);
        }
    }

    [Fact]
    public async Task AssignmentRepository_Delete_RemovesQuestionsAndNotificationRows()
    {
        var data = await _fixture.SeedAsync();
        int assignmentId;
        var eventId = Guid.NewGuid();
        var created = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.FromHours(7));
        var due = created.AddDays(7);
        await using (var db = _fixture.CreateContext())
        {
            var assignment = new Assignment { ClassId = data.ClassId, Title = "Bài sẽ xóa", Type = AssignmentTypes.Quiz, MaxScore = 10, Deadline = new DateTime(2027, 1, 1) };
            await new AssignmentRepository(db).AddAsync(assignment,
                [new Question { Content = "Q", QuestionType = QuestionTypes.MultipleChoice, OptionA = "x", OptionB = "y", CorrectAnswer = "A" }]);
            assignmentId = assignment.AssignmentId;

            // Dữ liệu module thông báo trỏ tới bài tập bằng khóa ngoại Restrict.
            db.AssignmentNotificationEvents.Add(new AssignmentNotificationEvent { EventId = eventId, AssignmentId = assignmentId, ClassRoomId = data.ClassId, Title = "Bài sẽ xóa", CreatedAt = created, DueAt = due });
            db.AssignmentNotificationRecipients.Add(new AssignmentNotificationRecipient { EventId = eventId, StudentId = data.StudentIds[0] });
            db.StudentNotifications.Add(new StudentNotification { EventId = eventId, AssignmentId = assignmentId, ClassRoomId = data.ClassId, StudentId = data.StudentIds[0], Kind = SIMS.Patterns.Observer.AssignmentNotificationKind.AssignmentCreated, Title = "Bài sẽ xóa", DueAt = due, CreatedAt = created });
            db.AssignmentDeadlineReminders.Add(new AssignmentDeadlineReminder { ReminderId = Guid.NewGuid(), SourceEventId = eventId, AssignmentId = assignmentId, ClassRoomId = data.ClassId, Kind = SIMS.Patterns.Observer.AssignmentNotificationKind.DeadlineReminder24Hours, DueAt = due, NotifyAt = due.AddHours(-24) });
            await db.SaveChangesAsync();
        }

        await using (var db = _fixture.CreateContext())
        {
            var repository = new AssignmentRepository(db);
            await repository.DeleteAsync((await repository.FindAsync(assignmentId))!);
        }

        await using (var check = _fixture.CreateContext())
        {
            Assert.False(await check.Assignments.AnyAsync(a => a.AssignmentId == assignmentId));
            Assert.False(await check.Questions.AnyAsync(q => q.AssignmentId == assignmentId));
            Assert.False(await check.AssignmentNotificationEvents.AnyAsync(e => e.EventId == eventId));
            Assert.False(await check.AssignmentNotificationRecipients.AnyAsync(r => r.EventId == eventId));
            Assert.False(await check.StudentNotifications.AnyAsync(n => n.AssignmentId == assignmentId));
            Assert.False(await check.AssignmentDeadlineReminders.AnyAsync(r => r.SourceEventId == eventId));
        }
    }
}
