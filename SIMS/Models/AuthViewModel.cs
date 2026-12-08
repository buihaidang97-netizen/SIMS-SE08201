namespace SIMS.Models;

// Gom login + register vào 1 trang (thẻ trượt). Mode quyết định mặt nào đang hiện.
public class AuthViewModel
{
    public LoginViewModel Login { get; set; } = new();
    public RegisterViewModel Register { get; set; } = new();
    public List<MajorListItemDto> Majors { get; set; } = new();
    public string Mode { get; set; } = "login";
}
