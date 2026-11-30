using System.ComponentModel.DataAnnotations;

namespace EventSphere.API.Models;

public class Booking
{
    public int Id { get; set; }

    [Required]
    public int UserId { get; set; }

    public User? User { get; set; }

    [Required]
    public int EventId { get; set; }

    public Event? Event { get; set; }

    public DateTime BookingDate { get; set; } = DateTime.UtcNow;

    [Required]
    [StringLength(20)]
    public string Status { get; set; } = "Confirmed";

    public bool? IsAttended { get; set; } = null;

    public DateTime? AttendanceMarkedAt { get; set; }
}