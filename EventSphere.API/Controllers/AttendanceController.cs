
using System.Security.Claims;
using EventSphere.API.Data;
using EventSphere.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventSphere.API.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize(Roles = RoleConstants.SuperAdmin + "," + RoleConstants.EventOrganiser)]
public class AttendanceController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public AttendanceController(ApplicationDbContext context)
    {
        _context = context;
    }

    // CHECK EVENT ACCESS
    private async Task<Event?> GetAccessibleEvent(int eventId)
    {
        var eventItem = await _context.Events
            .FirstOrDefaultAsync(e => e.Id == eventId);

        if (eventItem == null)
            return null;

        // Super Admin can manage all events.
        if (User.IsInRole(RoleConstants.SuperAdmin))
            return eventItem;

        // Organiser can manage only their own events.
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!int.TryParse(userIdClaim, out int userId))
            return null;

        if (eventItem.OrganizerId != userId)
            return null;

        return eventItem;
    }

    // GET PARTICIPANTS OF AN EVENT
    // GET: api/Attendance/events/1/participants
    [HttpGet("events/{eventId:int}/participants")]
    public async Task<IActionResult> GetParticipants(int eventId)
    {
        var eventItem = await GetAccessibleEvent(eventId);

        if (eventItem == null)
            return NotFound(new
            {
                message = "Event not found or you do not have permission."
            });

        var participants = await _context.Bookings
            .AsNoTracking()
            .Where(b =>
                b.EventId == eventId &&
                b.Status == "Confirmed")
            .OrderBy(b => b.BookingDate)
            .Select(b => new
            {
                bookingId = b.Id,
                participantId = b.UserId,
                participantName = b.User != null
                    ? b.User.FullName
                    : "Unknown",
                email = b.User != null
                    ? b.User.Email
                    : null,
                bookingDate = b.BookingDate,
                attendanceStatus = b.IsAttended == null
                    ? "Not Marked"
                    : b.IsAttended == true
                        ? "Present"
                        : "Absent",
                isAttended = b.IsAttended,
                attendanceMarkedAt = b.AttendanceMarkedAt
            })
            .ToListAsync();

        return Ok(new
        {
            eventId = eventItem.Id,
            eventTitle = eventItem.Title,
            totalParticipants = participants.Count,
            participants
        });
    }

    // MARK ATTENDANCE
    // PUT: api/Attendance/events/1/bookings/5
    [HttpPut("events/{eventId:int}/bookings/{bookingId:int}")]
    public async Task<IActionResult> MarkAttendance(
        int eventId,
        int bookingId,
        [FromBody] AttendanceRequest model)
    {
        var eventItem = await GetAccessibleEvent(eventId);

        if (eventItem == null)
            return NotFound(new
            {
                message = "Event not found or you do not have permission."
            });

        var booking = await _context.Bookings
            .FirstOrDefaultAsync(b =>
                b.Id == bookingId &&
                b.EventId == eventId);

        if (booking == null)
            return NotFound(new
            {
                message = "Booking not found for this event."
            });

        if (booking.Status != "Confirmed")
            return BadRequest(new
            {
                message = "Attendance can only be marked for confirmed bookings."
            });

        booking.IsAttended = model.IsAttended;
        booking.AttendanceMarkedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return Ok(new
        {
            message = model.IsAttended
                ? "Participant marked as Present."
                : "Participant marked as Absent.",
            bookingId = booking.Id,
            eventId = booking.EventId,
            participantId = booking.UserId,
            attendanceStatus = model.IsAttended
                ? "Present"
                : "Absent",
            attendanceMarkedAt = booking.AttendanceMarkedAt
        });
    }

    // GET ATTENDANCE REPORT
    // GET: api/Attendance/events/1/report
    [HttpGet("events/{eventId:int}/report")]
    public async Task<IActionResult> GetAttendanceReport(int eventId)
    {
        var eventItem = await GetAccessibleEvent(eventId);

        if (eventItem == null)
            return NotFound(new
            {
                message = "Event not found or you do not have permission."
            });

        var bookings = await _context.Bookings
            .AsNoTracking()
            .Where(b =>
                b.EventId == eventId &&
                b.Status == "Confirmed")
            .ToListAsync();

        int totalParticipants = bookings.Count;

        int present = bookings.Count(b => b.IsAttended == true);

        int absent = bookings.Count(b => b.IsAttended == false);

        int notMarked = bookings.Count(b => b.IsAttended == null);

        double attendancePercentage = totalParticipants == 0
            ? 0
            : Math.Round((double)present / totalParticipants * 100, 2);

        return Ok(new
        {
            eventId = eventItem.Id,
            eventTitle = eventItem.Title,
            totalParticipants,
            present,
            absent,
            notMarked,
            attendancePercentage
        });
    }
}

// ATTENDANCE REQUEST MODEL
public class AttendanceRequest
{
    public bool IsAttended { get; set; }
}
