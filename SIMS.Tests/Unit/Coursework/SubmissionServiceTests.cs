using SIMS.Models;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Fakes.Coursework;

namespace SIMS.Tests.Unit.Coursework;

public sealed class SubmissionServiceTests
{
    private const int Student = 20;
    private const int DroppedStudent = 21;
    private readonly CourseworkTestContext _ctx = new();

    private Assignment AddAssignment(string type, DateTime? deadline = null, bool showAnswers = true)
    {
        var assignment = new Assignment
        {
            AssignmentId = _ctx.Store.NextId++, ClassId = 1, Title = "Bài " + type, Type = type, MaxScore = 10,
            Deadline = deadline ?? CourseworkTestContext.Now.AddDays(3), ShowAnswers = showAnswers
        };
        _ctx.Store.Assignments.Add(assignment);
        if (type == AssignmentTypes.Quiz)
        {
            _ctx.Store.Questions.Add(new Question { QuestionId = 1, AssignmentId = assignment.AssignmentId, QuestionType = QuestionTypes.MultipleChoice, Content = "Q1", OptionA = "x", OptionB = "y", CorrectAnswer = "A", Explanation = "Vì A" });
            _ctx.Store.Questions.Add(new Question { QuestionId = 2, AssignmentId = assignment.AssignmentId, QuestionType = QuestionTypes.FillBlank, Content = "Q2", CorrectText = "class" });
        }
        return assignment;
    }

    [Fact]
    public async Task SubmitQuiz_GradesImmediately_AndOnlyOnce()
    {
        var quiz = AddAssignment(AssignmentTypes.Quiz);
        var service = _ctx.SubmissionService();

        var first = await service.SubmitQuizAsync(Student, quiz.AssignmentId, new Dictionary<int, string?> { [1] = "a", [2] = "Class", [999] = "B" });
        var second = await service.SubmitQuizAsync(Student, quiz.AssignmentId, new Dictionary<int, string?> { [1] = "B" });

        Assert.True(first.Succeeded);
        Assert.Equal(CourseworkResultCode.Closed, second.Code);
        var submission = Assert.Single(_ctx.Store.Submissions);
        Assert.Equal(10, submission.Score);
        Assert.NotNull(submission.GradedAt);
        Assert.Equal(2, _ctx.Store.Details.Count);
        Assert.Equal("A", _ctx.Store.Details.Single(d => d.QuestionId == 1).SelectedOption);
    }

    [Fact]
    public async Task QuizDetail_HidesAnswersWhenTeacherDisallows()
    {
        var quiz = AddAssignment(AssignmentTypes.Quiz, showAnswers: false);
        var service = _ctx.SubmissionService();
        await service.SubmitQuizAsync(Student, quiz.AssignmentId, new Dictionary<int, string?> { [1] = "B" });

        var detail = await service.GetDetailAsync(Student, quiz.AssignmentId);

        Assert.NotNull(detail);
        Assert.True(detail.ScoreVisible);
        Assert.Equal(0, detail.Submission!.Score);
        Assert.All(detail.Review, q => Assert.Null(q.CorrectAnswer ?? q.CorrectText ?? q.Explanation));
        Assert.All(detail.Review, q => Assert.Null(q.IsCorrect));
    }

    [Fact]
    public async Task SubmitEssay_AfterDeadline_IsClosed()
    {
        var essay = AddAssignment(AssignmentTypes.Essay, CourseworkTestContext.Now.AddMinutes(-1));

        var result = await _ctx.SubmissionService().SubmitEssayAsync(Student, essay.AssignmentId, FakeFileStorage.Pdf(), null);

        Assert.Equal(CourseworkResultCode.Closed, result.Code);
        Assert.Empty(_ctx.Files.Files);
    }

    [Fact]
    public async Task SubmitEssay_StudentNotActiveInClass_IsForbidden()
    {
        var essay = AddAssignment(AssignmentTypes.Essay);

        var result = await _ctx.SubmissionService().SubmitEssayAsync(DroppedStudent, essay.AssignmentId, FakeFileStorage.Pdf(), null);

        Assert.Equal(CourseworkResultCode.Forbidden, result.Code);
    }

    [Theory]
    [InlineData("bai.docx", "%PDF-1.7")]
    [InlineData("bai.pdf", "không phải pdf")]
    public async Task SubmitEssay_RejectsNonPdf(string name, string content)
    {
        var essay = AddAssignment(AssignmentTypes.Essay);

        var result = await _ctx.SubmissionService().SubmitEssayAsync(Student, essay.AssignmentId, FakeFileStorage.File(name, content), null);

        Assert.Equal(CourseworkResultCode.Invalid, result.Code);
        Assert.Empty(_ctx.Store.Submissions);
    }

    [Fact]
    public async Task SubmitEssay_Resubmit_ReplacesOldFile_UntilGraded()
    {
        var essay = AddAssignment(AssignmentTypes.Essay);
        var service = _ctx.SubmissionService();

        await service.SubmitEssayAsync(Student, essay.AssignmentId, FakeFileStorage.Pdf("lan1.pdf"), "Lần 1");
        var oldPath = _ctx.Store.Submissions.Single().SubmitFilePath;
        var again = await service.SubmitEssayAsync(Student, essay.AssignmentId, FakeFileStorage.Pdf("lan2.pdf"), "Lần 2");

        Assert.True(again.Succeeded);
        var submission = Assert.Single(_ctx.Store.Submissions);
        Assert.EndsWith("lan2.pdf", submission.SubmitFilePath);
        Assert.Equal("Lần 2", submission.Content);
        Assert.Contains(oldPath!, _ctx.Files.Deleted);

        submission.Score = 8;
        var afterGrade = await service.SubmitEssayAsync(Student, essay.AssignmentId, FakeFileStorage.Pdf("lan3.pdf"), null);
        Assert.Equal(CourseworkResultCode.Closed, afterGrade.Code);
    }

    [Fact]
    public async Task EssayScore_VisibleToStudentOnlyAfterPublish()
    {
        var essay = AddAssignment(AssignmentTypes.Essay);
        var service = _ctx.SubmissionService();
        await service.SubmitEssayAsync(Student, essay.AssignmentId, FakeFileStorage.Pdf(), null);
        var submissionId = _ctx.Store.Submissions.Single().SubmissionId;

        var graded = await _ctx.Grading.GradeAsync(10, submissionId, 7.5, "Tốt");
        var before = await service.GetDetailAsync(Student, essay.AssignmentId);
        await _ctx.Grading.PublishAsync(10, essay.AssignmentId);
        var after = await service.GetDetailAsync(Student, essay.AssignmentId);

        Assert.True(graded.Succeeded);
        Assert.False(before!.ScoreVisible);
        Assert.Null(before.Submission!.Score);
        Assert.Null(before.Submission.Feedback);
        Assert.True(after!.ScoreVisible);
        Assert.Equal(7.5, after.Submission!.Score);
        Assert.Equal("Tốt", after.Submission.Feedback);
    }

    [Fact]
    public async Task Grades_AverageOnThangTen_CountsOnlyVisibleScores()
    {
        var quiz = AddAssignment(AssignmentTypes.Quiz);
        var essay = AddAssignment(AssignmentTypes.Essay);
        essay.MaxScore = 100;
        _ctx.Store.Submissions.Add(new Submission { SubmissionId = 500, AssignmentId = quiz.AssignmentId, UserId = Student, Score = 5 });
        _ctx.Store.Submissions.Add(new Submission { SubmissionId = 501, AssignmentId = essay.AssignmentId, UserId = Student, Score = 90 });

        var hidden = await _ctx.SubmissionService().GetGradesAsync(Student, null, null);
        essay.GradesPublishedAt = CourseworkTestContext.Now;
        var shown = await _ctx.SubmissionService().GetGradesAsync(Student, null, null);

        Assert.Equal(5, hidden.OverallAverage10);
        Assert.Equal(1, hidden.ScoredCount);
        Assert.Equal(7, shown.OverallAverage10);
        Assert.Equal(2, shown.ScoredCount);
    }
}
