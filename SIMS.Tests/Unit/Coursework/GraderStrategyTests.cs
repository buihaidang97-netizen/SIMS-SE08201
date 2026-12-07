using SIMS.Models;
using SIMS.Patterns.Strategy;
using SIMS.Tests.Fakes.Coursework;

namespace SIMS.Tests.Unit.Coursework;

public sealed class GraderStrategyTests
{
    private static readonly IReadOnlyList<QuizAnswerKey> Keys =
    [
        new(1, QuestionTypes.MultipleChoice, "B", null),
        new(2, QuestionTypes.CodeReading, "C", null),
        new(3, QuestionTypes.FillBlank, null, "virtual | abstract"),
        new(4, QuestionTypes.MultipleChoice, "A", null)
    ];

    [Theory]
    [InlineData(0)]
    [InlineData(7.25)]
    [InlineData(10)]
    public void EssayGrader_AcceptsManualScoreWithinScale(double score)
    {
        var outcome = new EssayGrader().Grade(new GradingInput(10, ManualScore: score));

        Assert.Equal(score, outcome.Score);
        Assert.Null(outcome.QuestionCount);
    }

    [Theory]
    [InlineData(-0.5)]
    [InlineData(10.5)]
    public void EssayGrader_RejectsScoreOutsideScale(double score)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new EssayGrader().Grade(new GradingInput(10, ManualScore: score)));
    }

    [Fact]
    public void EssayGrader_RequiresManualScore()
    {
        Assert.Throws<ArgumentException>(() => new EssayGrader().Grade(new GradingInput(10)));
    }

    [Fact]
    public void QuizGrader_ScoresProportionally_AndReportsEachQuestion()
    {
        var answers = new Dictionary<int, string?> { [1] = "b", [2] = "A", [3] = "  Abstract ", [4] = null };

        var outcome = new QuizGrader().Grade(new GradingInput(10, Questions: Keys, Answers: answers));

        Assert.Equal(5, outcome.Score);
        Assert.Equal(2, outcome.CorrectCount);
        Assert.Equal(4, outcome.QuestionCount);
        Assert.True(outcome.Correctness![1]);
        Assert.False(outcome.Correctness[2]);
        Assert.True(outcome.Correctness[3]);
        Assert.False(outcome.Correctness[4]);
    }

    [Fact]
    public void QuizGrader_RoundsToTwoDecimals()
    {
        var keys = Keys.Take(3).ToList();
        var answers = new Dictionary<int, string?> { [1] = "B" };

        var outcome = new QuizGrader().Grade(new GradingInput(10, Questions: keys, Answers: answers));

        Assert.Equal(3.33, outcome.Score);
    }

    [Fact]
    public void QuizGrader_WithoutQuestions_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => new QuizGrader().Grade(new GradingInput(10, Questions: [])));
    }

    [Theory]
    [InlineData("Quiz", 10)]
    [InlineData("quiz", 10)]
    [InlineData(" Essay ", 6)]
    public void GradingService_PicksGraderByAssignmentType(string type, double expected)
    {
        var grading = new CourseworkTestContext().Grading;
        var answers = Keys.ToDictionary(k => k.QuestionId, k => k.CorrectAnswer ?? "virtual");

        var outcome = grading.Grade(type, new GradingInput(10, ManualScore: 6, Questions: Keys, Answers: answers));

        Assert.Equal(expected, outcome.Score);
    }

    [Fact]
    public void GradingService_UnknownType_ThrowsNotSupported()
    {
        var grading = new CourseworkTestContext().Grading;

        Assert.Throws<NotSupportedException>(() => grading.Grade("Project", new GradingInput(10, ManualScore: 5)));
    }
}
