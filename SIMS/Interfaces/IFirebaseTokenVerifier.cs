namespace SIMS.Interfaces;

public record FirebaseUser(string Uid, string Email, string Name);

public interface IFirebaseTokenVerifier
{
    // Xác thực ID token do Firebase cấp (ký bởi Google). Ném nếu token không hợp lệ.
    Task<FirebaseUser> VerifyAsync(string idToken);
}
