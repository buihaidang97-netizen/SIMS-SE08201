using SIMS.Models;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Fakes.Coursework;

namespace SIMS.Tests.Unit.Coursework;

public sealed class AssignmentServiceTests
{
    private const int Teacher = 10;
    private readonly CourseworkTestContext _ctx = new();
    private static readonly DateTime Future = CourseworkTestContext.Now.AddDays(7);

    private static AssignmentSaveRequest Request(string type = AssignmentTypes.Essay, int classId = 1, DateTime? deadline = null,
        IReadOnlyList<QuestionInput>? questions = null, string title = "Bài tuần 1", int? id = null) =>
        new(id, classId, title, type, "Mô tả", deadline ?? Future, 10, true, false, questions ?? []);

    private static QuestionInput Mcq(string correct = "B") =>
        new("2 + 2 = ?", QuestionTypes.MultipleChoice, "3", "4", "5", null, correct, null, "Cộng cơ bản");

    [Fact]
    public async Task Create_Essay_SavesThenPublishesNotification()
    {
        var result = await _ctx.AssignmentService().CreateAsync(Teacher, Request(), FakeFileStorage.Pdf("de-bai.pdf"));

        Assert.True(result.Succeeded);
        Assert.False(result.IsWarning);
        var saved = Assert.Single(_ctx.Store.Assignments);
        Assert.Equal(result.Id, saved.AssignmentId);
        Assert.False(saved.ShowAnswers);
        Assert.NotNull(saved.AttachmentPath);
        var call = Assert.Single(_ctx.Notifications.Calls);
        Assert.Equal((Teacher, saved.AssignmentId, true), call);
    }

    [Fact]
    public async Task Create_NotificationFailure_KeepsAssignmentAndWarns()
    {
        _ctx.Notifications.Code = AssignmentNotificationDispatchCode.DeliveryFailed;

        var result = await _ctx.AssignmentService().CreateAsync(Teacher, Request(), null);

        Assert.True(result.Succeeded);
        Assert.True(result.IsWarning);
        Assert.Single(_ctx.Store.Assignments);
    }

    [Fact]
    public async Task Create_ForClassOfAnotherTeacher_IsForbiddenAndSavesNothing()
    {
        var result = await _ctx.AssignmentService().CreateAsync(Teacher, Request(classId: 2), null);

        Assert.Equal(CourseworkResultCode.Forbidden, result.Code);
        Assert.Empty(_ctx.Store.Assignments);
        Assert.Empty(_ctx.Notifications.Calls);
    }

    [Fact]
    public async Task Create_DeadlineInPast_IsInvalid()
    {
        var result = await _ctx.AssignmentService().CreateAsync(Teacher, Request(deadline: CourseworkTestContext.Now.AddMinutes(-1)), null);

        Assert.Equal(CourseworkResultCode.Invalid, result.Code);
        Assert.Equal(0, _ctx.Assignments.AddCalls);
    }

    [Fact]
    public async Task Create_QuizWithoutQuestions_IsInvalid()
    {
        var result = await _ctx.AssignmentService().CreateAsync(Teacher, Request(AssignmentTypes.Quiz), null);

        Assert.Equal(CourseworkResultCode.Invalid, result.Code);
        Assert.Contains("ít nhất 1 câu", result.Message);
    }

    [Fact]
    public async Task Create_QuizWithCorrectAnswerOnEmptyOption_IsInvalid()
    {
        var result = await _ctx.AssignmentService().CreateAsync(Teacher, Request(AssignmentTypes.Quiz, questions: [Mcq("D")]), null);

        Assert.Equal(CourseworkResultCode.Invalid, result.Code);
        Assert.Contains("Câu 1", result.Message);
    }

    [Fact]
    public async Task Create_Quiz_NormalisesQuestionsAndIgnoresAttachment()
    {
        var blank = new QuestionInput("Từ khóa ghi đè?", QuestionTypes.FillBlank, null, null, null, null, null, " override |  virtual ", null);
        var empty = new QuestionInput("", QuestionTypes.MultipleChoice, null, null, null, null, null, null, null);

        var result = await _ctx.AssignmentService().CreateAsync(Teacher,
            Request(AssignmentTypes.Quiz, questions: [Mcq("b"), empty, blank]), FakeFileStorage.Pdf());

        Assert.True(result.Succeeded);
        var saved = Assert.Single(_ctx.Store.Assignments);
        Assert.Null(saved.AttachmentPath);
        Assert.True(saved.ShowAnswers);
        Assert.Equal(2, _ctx.Store.Questions.Count);
        Assert.Equal("B", _ctx.Store.Questions[0].CorrectAnswer);
        Assert.Null(_ctx.Store.Questions[0].OptionD);
        Assert.Equal("override | virtual", _ctx.Store.Questions[1].CorrectText);
    }

    [Fact]
    public async Task Update_WithSubmissions_KeepsTypeAndQuestions()
    {
        var service = _ctx.AssignmentService();
        var created = await service.CreateAsync(Teacher, Request(AssignmentTypes.Quiz, questions: [Mcq()]), null);
        _ctx.Store.Submissions.Add(new Submission { SubmissionId = 1, AssignmentId = created.Id!.Value, UserId = 20 });

        var result = await service.UpdateAsync(Teacher,
            Request(AssignmentTypes.Essay, id: created.Id, title: "Đổi tên", questions: [Mcq(), Mcq()]), null);

        Assert.True(result.Succeeded);
        var saved = Assert.Single(_ctx.Store.Assignments);
        Assert.Equal("Đổi tên", saved.Title);
        Assert.Equal(AssignmentTypes.Quiz, saved.Type);
        Assert.Single(_ctx.Store.Questions);
    }

    [Fact]
    public async Task Details_OtherTeacher_GetsNothing_AdminCanView()
    {
        var created = await _ctx.AssignmentService().CreateAsync(Teacher, Request(), null);

        Assert.Null(await _ctx.AssignmentService().GetDetailsAsync(11, false, created.Id!.Value));
        var admin = await _ctx.AssignmentService().GetDetailsAsync(1, true, created.Id!.Value);
        Assert.NotNull(admin);
        Assert.False(admin.CanManage);
        Assert.Equal(1, admin.Counts.StudentCount);
    }

    [Fact]
    public async Task Delete_WithoutSubmissions_RemovesAssignmentQuestionsAndAttachment()
    {
        var created = await _ctx.AssignmentService().CreateAsync(Teacher, Request(type: AssignmentTypes.Quiz, questions: [Mcq()]), null);
        var saved = Assert.Single(_ctx.Store.Assignments);
        saved.AttachmentPath = "assignments/abc_de-bai.pdf";
        _ctx.Files.Files["assignments/abc_de-bai.pdf"] = [1];

        var result = await _ctx.AssignmentService().DeleteAsync(Teacher, created.Id!.Value);

        Assert.True(result.Succeeded);
        Assert.Empty(_ctx.Store.Assignments);
        Assert.Empty(_ctx.Store.Questions);
        Assert.Contains("assignments/abc_de-bai.pdf", _ctx.Files.Deleted);
    }

    [Fact]
    public async Task Delete_WithSubmissions_IsBlocked()
    {
        var created = await _ctx.AssignmentService().CreateAsync(Teacher, Request(), null);
        _ctx.Store.Submissions.Add(new Submission { SubmissionId = 1, AssignmentId = created.Id!.Value, UserId = 20, SubmittedAt = CourseworkTestContext.Now });

        var result = await _ctx.AssignmentService().DeleteAsync(Teacher, created.Id.Value);

        Assert.Equal(CourseworkResultCode.Invalid, result.Code);
        Assert.Single(_ctx.Store.Assignments);
    }

    [Fact]
    public async Task Delete_ByTeacherOfAnotherClass_IsForbidden()
    {
        var created = await _ctx.AssignmentService().CreateAsync(Teacher, Request(), null);

        var result = await _ctx.AssignmentService().DeleteAsync(11, created.Id!.Value);

        Assert.Equal(CourseworkResultCode.Forbidden, result.Code);
        Assert.Single(_ctx.Store.Assignments);
    }
}
