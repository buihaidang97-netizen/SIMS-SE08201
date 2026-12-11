using SIMS.Models;

namespace SIMS.Interfaces;

public interface IOtpService
{
    Task IssueAsync(PendingOtp pending);
    OtpViewModel CreatePreview();
    PendingOtp? GetCurrent();
    OtpVerifyResult Verify(string? code);
    int GetResendCooldownSeconds(PendingOtp pending);
    OtpViewModel BuildViewModel(PendingOtp pending);
    void Clear();
    void MarkResetVerified(string email);
    string? GetVerifiedResetEmail();
    void ClearResetVerified();
}

