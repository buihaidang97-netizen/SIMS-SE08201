    using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.Patterns.Factory;
using SIMS.Patterns.Strategy;
using SIMS.Repositories;
using SIMS.Services;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Fakes;

namespace SIMS.Tests.Integration;

/// <summary>Render các trang Bài tập / Chấm điểm / Nộp bài / Báo cáo / Học liệu qua HTTP thật trên SQL Server.</summary>
[Trait("Category", "SqlServer")]
public sealed class CourseworkHttpTests : IClassFixture<AttendanceSqlServerFixture>
{
    private const string Password = "test-password-123";
    private readonly AttendanceSqlServerFixture _fixture;

    public CourseworkHttpTests(AttendanceSqlServerFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task TeacherStudentAndAdminPages_RenderAndCoreFlowsWork()
    {
        var data = await SeedAsync();
        var uploads = Path.Combine(Path.GetTempPath(), "sims-coursework-http-" + Guid.NewGuid().ToString("N"));
        try
        {
            await using var host = await NotificationsHttpTestHost.StartAsync(_fixture, configure: services => AddCoursework(services, uploads));

            using var teacher = host.CreateClient();
            await LoginAsync(teacher, data.TeacherEmail);
            Assert.Contains("Quiz HTTP", await Page(teacher, "/Assignment"));
            Assert.Contains("Ngân hàng câu hỏi", await Page(teacher, $"/Assignment/Details/{data.QuizId}"));
            await Page(teacher, $"/Assignment/Edit/{data.QuizId}");
            var create = await Page(teacher, "/Assignment/Create");

            var created = await teacher.PostAsync("/Assignment/Create", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = Token(create), ["ClassId"] = data.ClassId.ToString(), ["Title"] = "Quiz tạo qua form",
                ["Type"] = AssignmentTypes.Quiz, ["Deadline"] = DateTime.Now.AddDays(3).ToString("yyyy-MM-ddTHH:mm"), ["MaxScore"] = "7.5",
                ["ShowAnswers"] = "true", ["Questions[0].Content"] = "1 + 1 = ?", ["Questions[0].QuestionType"] = QuestionTypes.MultipleChoice,
                ["Questions[0].OptionA"] = "1", ["Questions[0].OptionB"] = "2", ["Questions[0].CorrectAnswer"] = "B"
            }));
            Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
            Assert.Contains("Quiz tạo qua form", await Page(teacher, created.Headers.Location!.OriginalString));
            await using (var db = _fixture.CreateContext())
                Assert.Equal(7.5, db.Assignments.Single(a => a.Title == "Quiz tạo qua form" && a.ClassId == data.ClassId).MaxScore);

            var board = await Page(teacher, $"/Grading/Index/{data.EssayId}");
            Assert.Contains("Chờ chấm", board);
            var grade = await Page(teacher, $"/Grading/Submission/{data.EssaySubmissionId}");
            var graded = await teacher.PostAsync("/Grading/Grade", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = Token(grade), ["SubmissionId"] = data.EssaySubmissionId.ToString(), ["Score"] = "8.5", ["Feedback"] = "Tốt"
            }));
            Assert.Equal(HttpStatusCode.Redirect, graded.StatusCode);
            Assert.Contains("Đã lưu điểm", await Page(teacher, graded.Headers.Location!.OriginalString));

            Assert.Contains("Báo cáo điểm số", await Page(teacher, "/Report"));
            await Page(teacher, "/Report?tab=attendance");
            var csv = await teacher.GetAsync($"/Report/Export?tab=grades&classId={data.ClassId}&format=csv");
            Assert.Equal("text/csv", csv.Content.Headers.ContentType?.MediaType);
            Assert.Equal("%PDF-", (await (await teacher.GetAsync("/Report/Export?format=pdf")).Content.ReadAsStringAsync())[..5]);
            Assert.Equal(HttpStatusCode.BadRequest, (await teacher.GetAsync("/Report/Export?format=xlsx")).StatusCode);
            await Page(teacher, "/Material");

            using var student = host.CreateClient();
            await LoginAsync(student, data.StudentEmail);
            Assert.Contains("Quiz HTTP", await Page(student, "/Submission"));
            var detail = await Page(student, $"/Submission/Details/{data.EssayId}");
            Assert.DoesNotContain("8.5", detail);
            var quiz = await Page(student, $"/Submission/Quiz/{data.QuizId}");
            var submitted = await student.PostAsync("/Submission/SubmitQuiz", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = Token(quiz), ["AssignmentId"] = data.QuizId.ToString(), [$"Answers[{data.QuestionId}]"] = "A"
            }));
            Assert.Equal(HttpStatusCode.Redirect, submitted.StatusCode);
            Assert.Contains("1/1 câu đúng", await Page(student, submitted.Headers.Location!.OriginalString));
            Assert.Contains("Điểm TB tích lũy", await Page(student, "/Submission/Grades"));
            await Page(student, "/Material");
            var denied = await student.GetAsync("/Assignment");
            Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
            Assert.Contains("/Login/Denied", denied.Headers.Location!.OriginalString);

            using var admin = host.CreateClient();
            await LoginAsync(admin, data.AdminEmail);
            var adminList = await Page(admin, "/Assignment");
            Assert.DoesNotContain("Tạo bài tập", adminList);
            await Page(admin, "/Report?tab=courses");
            await Page(admin, "/Report?tab=users");
        }
        finally
        {
            if (Directory.Exists(uploads)) Directory.Delete(uploads, recursive: true);
        }
    }

    private static void AddCoursework(IServiceCollection services, string uploads)
    {
        services.AddSingleton<AssignmentClock>();
        services.AddSingleton<IFileStorage>(new LocalFileStorage(uploads));
        services.AddSingleton<IAssignmentGrader, EssayGrader>();
        services.AddSingleton<IAssignmentGrader, QuizGrader>();
        services.AddSingleton<IReportExporterFactory, ReportExporterFactory>();
        services.AddSingleton<IAnnotatedPdfBuilder, AnnotatedPdfBuilder>();
        services.AddScoped<IAssignmentRepository, AssignmentRepository>();
        services.AddScoped<ISubmissionRepository, SubmissionRepository>();
        services.AddScoped<IMaterialRepository, MaterialRepository>();
        services.AddScoped<IReportRepository, ReportRepository>();
        services.AddScoped<IGradingService, GradingService>();
        services.AddScoped<IAssignmentService, AssignmentService>();
        services.AddScoped<ISubmissionService, SubmissionService>();
        services.AddScoped<IMaterialService, MaterialService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IAssignmentNotificationService, NoopNotifications>();
    }

    private async Task<Scenario> SeedAsync()
    {
        var data = await _fixture.SeedAsync();
        await using var db = _fixture.CreateContext();
        var hash = BCrypt.Net.BCrypt.HashPassword(Password);
        foreach (var user in db.Users.Where(u => u.UserId == data.TeacherId || u.UserId == data.StudentIds[0]))
            user.HashPassword = hash;
        var admin = new User { Email = $"admin-{Guid.NewGuid():N}@test.invalid", Role = Roles.Admin, FullName = "Admin", HashPassword = hash };
        db.Users.Add(admin);

        var deadline = DateTime.Now.AddDays(5);
        var quiz = new Assignment { ClassId = data.ClassId, Title = "Quiz HTTP", Type = AssignmentTypes.Quiz, MaxScore = 10, Deadline = deadline, ShowAnswers = true };
        var essay = new Assignment { ClassId = data.ClassId, Title = "Tự luận HTTP", Type = AssignmentTypes.Essay, MaxScore = 10, Deadline = deadline };
        db.Assignments.AddRange(quiz, essay);
        await db.SaveChangesAsync();
        var question = new Question { AssignmentId = quiz.AssignmentId, Content = "Chọn A", QuestionType = QuestionTypes.MultipleChoice, OptionA = "Đúng", OptionB = "Sai", CorrectAnswer = "A", Explanation = "Vì A đúng" };
        var submission = new Submission { AssignmentId = essay.AssignmentId, UserId = data.StudentIds[0], Content = "Ghi chú", SubmittedAt = DateTime.Now };
        db.Questions.Add(question);
        db.Submissions.Add(submission);
        await db.SaveChangesAsync();

        var emails = db.Users.Where(u => u.UserId == data.TeacherId || u.UserId == data.StudentIds[0]).ToDictionary(u => u.UserId, u => u.Email);
        return new(data.ClassId, emails[data.TeacherId], emails[data.StudentIds[0]], admin.Email, quiz.AssignmentId, essay.AssignmentId,
            question.QuestionId, submission.SubmissionId);
    }

    private static async Task<string> Page(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        var html = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{url} trả về {(int)response.StatusCode}");
        return WebUtility.HtmlDecode(html);
    }

    private static string Token(string html) =>
        Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;

    private static async Task LoginAsync(HttpClient client, string email)
    {
        var html = await client.GetStringAsync("/Login");
        var response = await client.PostAsync("/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Login.Email"] = email, ["Login.Password"] = Password, ["__RequestVerificationToken"] = Token(WebUtility.HtmlDecode(html))
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private sealed record Scenario(int ClassId, string TeacherEmail, string StudentEmail, string AdminEmail, int QuizId, int EssayId,
        int QuestionId, int EssaySubmissionId);

    private sealed class NoopNotifications : IAssignmentNotificationService
    {
        public Task<AssignmentNotificationDispatchResult> PublishCreatedAsync(int actorUserId, int assignmentId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new AssignmentNotificationDispatchResult(AssignmentNotificationDispatchCode.Success, RecipientCount: 1));
    }
}
