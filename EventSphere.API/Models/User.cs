
using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace EventSphere.API.Models;

public class User : IdentityUser<int>
{
    [Required]
    [StringLength(100)]
    public string FullName { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public string Role { get; set; } = "Participant";
}
