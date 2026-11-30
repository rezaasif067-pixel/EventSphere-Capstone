
using System.ComponentModel.DataAnnotations;

namespace EventSphere.API.DTOs;

public class CreateBookingDto
{
    [Required]
    [Range(1, int.MaxValue)]
    public int EventId { get; set; }
}
