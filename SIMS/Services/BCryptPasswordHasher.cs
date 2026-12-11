using SIMS.Interfaces;

namespace SIMS.Services;

/// <summary>Cài đặt IPasswordHasher sử dụng thuật toán BCrypt.</summary>
public sealed class BCryptPasswordHasher : IPasswordHasher
{
    public string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password);

    public bool Verify(string password, string hash) => BCrypt.Net.BCrypt.Verify(password, hash);
}
