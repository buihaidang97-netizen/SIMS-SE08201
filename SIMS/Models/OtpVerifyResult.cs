namespace SIMS.Models;

public sealed record OtpVerifyResult(
    OtpStatus Status,
    PendingOtp? Pending = null,
    int RemainingAttempts = 0);

