namespace SIMS.Interfaces;

/// <summary>DIP: trừu tượng hóa thuật toán băm mật khẩu để Service/Controller không phụ thuộc trực tiếp vào thư viện BCrypt.</summary>
public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}
