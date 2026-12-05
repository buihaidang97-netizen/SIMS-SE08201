namespace SIMS.Models;

public enum AssignmentNotificationDispatchCode
{
    Success,
    Forbidden,
    NotFound,
    InvalidData,
    CommitRequired,
    SourceChanged,
    Expired,
    StorageUnavailable,
    DeliveryFailed
}
