using System.ComponentModel.DataAnnotations;

namespace EventSphere.API.Models;

public class Event
{
    public int Id { get; set; }

    [Required]
    [StringLength(150)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(3000)]
    public string Description { get; set; } = string.Empty;

    [Required]
    [StringLength(150)]
    public string Category { get; set; } = "Other";

    [Required]
    [StringLength(250)]
    public string Location { get; set; } = string.Empty;

    public DateTime EventDate { get; set; }

    [Range(1, 100000)]
    public int Capacity { get; set; }

    public int BookedSeats { get; set; } = 0;

    public bool IsPublished { get; set; } = false;

    public int OrganizerId { get; set; }

    public User? Organizer { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}