
using System.ComponentModel.DataAnnotations;

namespace EventSphere.API.DTOs;

public class CreateEventDto
{
    [Required]
    [StringLength(150, MinimumLength = 3)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(3000, MinimumLength = 10)]
    public string Description { get; set; } = string.Empty;

    [Required]
    [StringLength(150)]
    public string Category { get; set; } = "Other";

    [Required]
    [StringLength(250)]
    public string Location { get; set; } = string.Empty;

    [Required]
    public DateTime EventDate { get; set; }

    [Range(1, 100000)]
    public int Capacity { get; set; }
}
