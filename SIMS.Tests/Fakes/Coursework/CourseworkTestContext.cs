using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SIMS.Models;
using SIMS.Patterns.Strategy;
using SIMS.Services;

namespace SIMS.Tests.Fakes.Coursework;

/// <summary>Dựng các Service của module bài tập trên fake, với "bây giờ" cố định 01/12/2026 10:00 giờ Việt Nam.</summary>
public sealed class CourseworkTestContext
{
    public static readonly DateTime Now = new(2026, 12, 1, 10, 0, 0);

    public CourseworkStore Store { get; } = CourseworkStore.Default();
    public FakeFileStorage Files { get; } = new();
    public FakeAssignmentNotificationService Notifications { get; }
    public FakeAssignmentRepository Assignments { get; }
    public FakeSubmissionRepository Submissions { get; }
    public AssignmentClock Clock { get; }
    public GradingService Grading { get; }

    public CourseworkTestContext()
    {
        Notifications = new FakeAssignmentNotificationService(Store);
        Assignments = new FakeAssignmentRepository(Store);
        Submissions = new FakeSubmissionRepository(Store);
        Clock = new AssignmentClock(new FixedClock(new DateTimeOffset(Now, TimeSpan.FromHours(7))),
            Options.Create(new AssignmentNotificationOptions()));
        Grading = new GradingService([new EssayGrader(), new QuizGrader()], Assignments, Submissions, Files, Clock, new AnnotatedPdfBuilder());
    }

    public AssignmentService AssignmentService() =>
        new(Assignments, Files, Notifications, Clock, NullLogger<AssignmentService>.Instance);

    public SubmissionService SubmissionService() => new(Assignments, Submissions, Grading, Files, Clock);

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
    }
}
