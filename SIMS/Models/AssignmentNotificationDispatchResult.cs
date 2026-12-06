namespace SIMS.Models;

public sealed record AssignmentNotificationDispatchResult(AssignmentNotificationDispatchCode Code,
    Guid? EventId = null, int RecipientCount = 0, bool AlreadyPublished = false)
{
    public bool Succeeded => Code == AssignmentNotificationDispatchCode.Success;
}
