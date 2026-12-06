namespace SIMS.Models;

public sealed record NotificationResult<T>(NotificationResultCode Code, T? Data = default)
{
    public bool Succeeded => Code == NotificationResultCode.Success;
}
