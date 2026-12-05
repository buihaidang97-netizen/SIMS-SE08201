using System.ComponentModel.DataAnnotations;

namespace SIMS.Models;

public class ForgotPasswordViewModel
{
    [Required(ErrorMessage = "Nhập email")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    public string Email { get; set; } = "";
}
