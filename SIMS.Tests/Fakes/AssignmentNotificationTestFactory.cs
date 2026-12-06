using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SIMS.Models;
using SIMS.Patterns.Observer;
using SIMS.Repositories;
using SIMS.Services;
using SIMS.SimsDB;

namespace SIMS.Tests.Fakes;

internal static class AssignmentNotificationTestFactory
{
    public static AssignmentNotificationRepository Repository(SimsDbContext db)
        => new(db, NullLogger<AssignmentNotificationRepository>.Instance);

    public static AssignmentNotificationService Service(SimsDbContext db, TimeProvider clock,
        IAssignmentObserver[]? observers = null, TimeSpan? offset = null)
        => new(Repository(db),
            new AssignmentPublisher(observers ?? [new StudentNotifier(NotificationTestData.Sink(db, clock))]), clock,
            Options.Create(new AssignmentNotificationOptions { DeadlineUtcOffset = offset ?? TimeSpan.FromHours(7) }),
            NullLogger<AssignmentNotificationService>.Instance);
}
