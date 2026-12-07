using SIMS.Models;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Fakes.Coursework;

namespace SIMS.Tests.Unit.Coursework;

public sealed class GradingServiceTests
{
    private readonly CourseworkTestContext _ctx = new();

    private (Assignment Assignment, Submission Submission) Essay()
    {
        var assignment = new Assignment { AssignmentId = 1, ClassId = 1, Title = "Tự luận", Type = AssignmentTypes.Essay, MaxScore = 10, Deadline = CourseworkTestContext.Now.AddDays(1) };
        var submission = new Submission { SubmissionId = 7, AssignmentId = 1, UserId = 20, SubmittedAt = CourseworkTestContext.Now };
        _ctx.Store.Assignments.Add(assignment);
        _ctx.Store.Submissions.Add(submission);
        return (assignment, submission);
    }

    [Fact]
    public async Task Grade_Essay_SavesScoreFeedbackAndTime()
    {
        var (_, submission) = Essay();

        var result = await _ctx.Grading.GradeAsync(10, 7, 8.25, "  Bài tốt  ");

        Assert.True(result.Succeeded);
        Assert.Equal(8.25, submission.Score);
        Assert.Equal("Bài tốt", submission.Feedback);
        Assert.Equal(CourseworkTestContext.Now, submission.GradedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(11.0)]
    public async Task Grade_Essay_InvalidScore_ReturnsMessageWithoutSaving(double? score)
    {
        var (_, submission) = Essay();

        var result = await _ctx.Grading.GradeAsync(10, 7, score, null);

        Assert.Equal(CourseworkResultCode.Invalid, result.Code);
        Assert.DoesNotContain("Parameter", result.Message);
        Assert.Null(submission.Score);
    }

    [Fact]
    public async Task Grade_ByTeacherOfAnotherClass_IsForbidden()
    {
        Essay();

        var result = await _ctx.Grading.GradeAsync(11, 7, 5, null);

        Assert.Equal(CourseworkResultCode.Forbidden, result.Code);
    }

    [Fact]
    public async Task Board_CountsRosterAndIncludesStudentsWhoLeftWithSubmission()
    {
        Essay();
        _ctx.Store.Submissions.Add(new Submission { SubmissionId = 8, AssignmentId = 1, UserId = 21, Score = 6 });

        var board = await _ctx.Grading.GetBoardAsync(10, 1, GradingBoardViewModel.FilterWaiting, null);

        Assert.NotNull(board);
        Assert.Equal(2, board.Total);
        Assert.Equal(2, board.Submitted);
        Assert.Equal(1, board.Waiting);
        var waiting = Assert.Single(board.Rows);
        Assert.Equal(20, waiting.StudentId);
        Assert.Null(await _ctx.Grading.GetBoardAsync(11, 1, null, null));
    }

    [Fact]
    public async Task Publish_SetsPublishedTimeOnce()
    {
        var (assignment, _) = Essay();

        var first = await _ctx.Grading.PublishAsync(10, 1);
        var publishedAt = assignment.GradesPublishedAt;
        var second = await _ctx.Grading.PublishAsync(10, 1);

        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);
        Assert.Equal(CourseworkTestContext.Now, publishedAt);
        Assert.Equal(publishedAt, assignment.GradesPublishedAt);
    }

    // Ảnh PNG 1x1 hợp lệ, đại diện cho một trang bài đã vẽ chấm gửi từ trình duyệt.
    private static readonly byte[] PagePng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private static UploadedFile Page(byte[]? bytes = null) =>
        new("trang-1.png", (bytes ?? PagePng).Length, new MemoryStream(bytes ?? PagePng));

    [Fact]
    public async Task Grade_WithAnnotatedPages_SavesGradedPdfAndReplacesOldOne()
    {
        var (_, submission) = Essay();
        submission.SubmitFilePath = "submissions/00000000000000000000000000000001_bai-lam.pdf";
        submission.GradedCanvasPath = "graded/old_bai-da-cham.pdf";
        _ctx.Files.Files["graded/old_bai-da-cham.pdf"] = [1];

        var result = await _ctx.Grading.GradeAsync(10, 7, 9, null, [Page(), Page()]);

        Assert.True(result.Succeeded);
        Assert.NotNull(submission.GradedCanvasPath);
        Assert.StartsWith("graded/", submission.GradedCanvasPath);
        Assert.StartsWith("%PDF-", System.Text.Encoding.ASCII.GetString(_ctx.Files.Files[submission.GradedCanvasPath!], 0, 5));
        Assert.Contains("graded/old_bai-da-cham.pdf", _ctx.Files.Deleted);
    }

    [Fact]
    public async Task Grade_WithPagesThatAreNotImages_IsInvalidAndKeepsOldAnnotation()
    {
        var (_, submission) = Essay();
        submission.SubmitFilePath = "submissions/00000000000000000000000000000001_bai-lam.pdf";
        submission.GradedCanvasPath = "graded/old_bai-da-cham.pdf";
        _ctx.Files.Files["graded/old_bai-da-cham.pdf"] = [1];

        var result = await _ctx.Grading.GradeAsync(10, 7, 9, null, [Page("<script>"u8.ToArray())]);

        Assert.Equal(CourseworkResultCode.Invalid, result.Code);
        Assert.Equal("graded/old_bai-da-cham.pdf", submission.GradedCanvasPath);
        Assert.Null(submission.Score);
        Assert.Single(_ctx.Files.Files);
    }

    [Fact]
    public async Task Grade_WithPagesOnSubmissionWithoutFile_IsInvalid()
    {
        Essay();

        var result = await _ctx.Grading.GradeAsync(10, 7, 9, null, [Page()]);

        Assert.Equal(CourseworkResultCode.Invalid, result.Code);
    }

    [Fact]
    public async Task Grade_RemoveAnnotation_ClearsPathAndDeletesFile()
    {
        var (_, submission) = Essay();
        submission.GradedCanvasPath = "graded/old_bai-da-cham.pdf";
        _ctx.Files.Files["graded/old_bai-da-cham.pdf"] = [1];

        var result = await _ctx.Grading.GradeAsync(10, 7, 6, null, removeAnnotation: true);

        Assert.True(result.Succeeded);
        Assert.Null(submission.GradedCanvasPath);
        Assert.Contains("graded/old_bai-da-cham.pdf", _ctx.Files.Deleted);
    }

    [Fact]
    public async Task GradedFile_StudentSeesItOnlyAfterPublish()
    {
        var (assignment, submission) = Essay();
        submission.SubmitFilePath = "submissions/00000000000000000000000000000001_bai-lam.pdf";
        await _ctx.Grading.GradeAsync(10, 7, 9, null, [Page()]);

        Assert.Null(await _ctx.SubmissionService().OpenGradedFileAsync(20, assignment.AssignmentId));

        await _ctx.Grading.PublishAsync(10, assignment.AssignmentId);
        var file = await _ctx.SubmissionService().OpenGradedFileAsync(20, assignment.AssignmentId);
        Assert.NotNull(file);
        Assert.Equal("bai-lam-da-cham.pdf", file!.DownloadName);
        Assert.Null(await _ctx.Grading.OpenGradedFileAsync(11, 7));
    }
}
