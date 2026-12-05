using Microsoft.Extensions.Options;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.Patterns.Observer;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

public sealed class DeadlineReminderService(IDeadlineReminderRepository repository, TimeProvider clock,
    IOptions<AssignmentNotificationOptions> assignmentOptions, IOptions<DeadlineReminderOptions> reminderOptions)
    : IDeadlineReminderService
{
    private static readonly (AssignmentNotificationKind Kind, TimeSpan Lead)[] Milestones =
    [
        (AssignmentNotificationKind.DeadlineReminder24Hours, TimeSpan.FromHours(24)),
        (AssignmentNotificationKind.DeadlineReminder2Hours, TimeSpan.FromHours(2))
    ];

    /// <summary>Đối chiếu lịch và gửi mốc 24h/2h còn hợp lệ cho Student Active; lưu lịch và người nhận trong cùng giao dịch.</summary>
    public async Task<DeadlineReminderCycleResult> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var maxDeliveries = reminderOptions.Value.MaxDeliveriesPerCycle;
        if (maxDeliveries is < 1 or > 500) throw new ArgumentOutOfRangeException(nameof(maxDeliveries));
        var now = clock.GetUtcNow().ToUniversalTime();
        await using var transaction = await repository.TryBeginCycleAsync(cancellationToken);
        if (transaction == null) return new(LockBusy: true);

        var sources = await repository.GetSourcesAsync(cancellationToken);
        var jobs = (await repository.GetJobsAsync(cancellationToken)).ToList();
        var valid = new HashSet<Guid>();
        var scheduled = 0;
        var cancelled = 0;
        var skipped = 0;
        var sent = 0;
        var notifications = 0;

        foreach (var source in sources)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (source.ClassRoomId != source.OriginalClassRoomId || string.IsNullOrWhiteSpace(source.Title) || source.Title.Trim().Length > 500) continue;
            DateTimeOffset dueAt;
            try
            {
                // datetime2 được diễn giải theo offset cấu hình, không theo múi giờ máy chạy.
                dueAt = new DateTimeOffset(DateTime.SpecifyKind(source.Deadline, DateTimeKind.Unspecified),
                    assignmentOptions.Value.DeadlineUtcOffset).ToUniversalTime();
            }
            catch (ArgumentException) { continue; }
            if (dueAt <= now) continue;

            foreach (var (kind, lead) in Milestones)
            {
                DateTimeOffset notifyAt;
                try { notifyAt = dueAt - lead; }
                catch (ArgumentOutOfRangeException) { continue; }
                var job = jobs.SingleOrDefault(item => item.SourceEventId == source.EventId && item.DueAt == dueAt && item.Kind == kind);
                if (job == null)
                {
                    job = new AssignmentDeadlineReminder
                    {
                        ReminderId = Guid.NewGuid(),
                        SourceEventId = source.EventId,
                        AssignmentId = source.AssignmentId,
                        ClassRoomId = source.ClassRoomId,
                        DueAt = dueAt,
                        NotifyAt = notifyAt,
                        Kind = kind
                    };
                    repository.AddJob(job);
                    jobs.Add(job);
                    scheduled++;
                }
                valid.Add(job.ReminderId);
                // Khôi phục hạn cũ chỉ mở lại lịch chưa gửi; không mở lại Sent hoặc Skipped.
                if (job.Status == "Cancelled") { job.Status = "Pending"; job.CompletedAt = null; }
                if (job.Status != "Pending") continue;
                var windowEnd = kind == AssignmentNotificationKind.DeadlineReminder24Hours ? dueAt - TimeSpan.FromHours(2) : dueAt;
                if (source.CreatedAt > notifyAt || now >= windowEnd)
                {
                    job.Status = "Skipped";
                    job.CompletedAt = now;
                    skipped++;
                }
            }
        }

        foreach (var obsolete in jobs.Where(item => item.Status == "Pending" && !valid.Contains(item.ReminderId)))
        {
            obsolete.Status = "Cancelled";
            obsolete.CompletedAt = now;
            cancelled++;
        }

        foreach (var job in jobs.Where(item => item.Status == "Pending" && item.NotifyAt <= now)
                     .OrderBy(item => item.NotifyAt).ThenBy(item => item.ReminderId).Take(maxDeliveries))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var source = sources.Single(item => item.EventId == job.SourceEventId);
            // Chỉ sinh viên đang ghi danh Active tại giờ nhắc; dùng so sánh ordinal, loại cả trailing spaces.
            var candidates = await repository.GetRecipientCandidatesAsync(job.ClassRoomId, cancellationToken);
            var studentIds = candidates.Where(item => item.StudentId > 0 && item.Role == Roles.Student && item.EnrollmentStatus == "Active")
                .Select(item => item.StudentId).Distinct().ToArray();
            foreach (var studentId in studentIds)
            {
                cancellationToken.ThrowIfCancellationRequested();
                repository.AddNotification(new AssignmentNotification(job.ReminderId, job.AssignmentId, job.ClassRoomId,
                    studentId, job.Kind, source.Title.Trim(), job.DueAt), now);
            }
            job.Status = "Sent";
            job.CompletedAt = now;
            sent++;
            notifications += studentIds.Length;
        }

        // Một commit cho toàn bộ lịch và người nhận; mọi lỗi/hủy đều rollback qua DisposeAsync.
        await transaction.CommitAsync(cancellationToken);
        return new(scheduled, sent, notifications, cancelled, skipped);
    }
}
