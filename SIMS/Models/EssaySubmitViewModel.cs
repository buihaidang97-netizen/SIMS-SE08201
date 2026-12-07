using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace SIMS.Models;

public sealed class EssaySubmitViewModel
{
    [Range(1, int.MaxValue)]
    public int AssignmentId { get; set; }

    public IFormFile? File { get; set; }

    [StringLength(2000, ErrorMessage = "Ghi chú tối đa 2000 ký tự")]
    public string? Note { get; set; }
}
