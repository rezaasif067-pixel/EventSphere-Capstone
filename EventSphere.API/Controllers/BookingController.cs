
using System.Data;
using System.Security.Claims;
using EventSphere.API.Data;
using EventSphere.API.DTOs;
using EventSphere.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventSphere.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = RoleConstants.Participant)]
public class BookingController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public BookingController(ApplicationDbContext context)
    {
        _context = context;
    }

    private bool TryGetUserId(out int userId)
    {
        return int.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out userId
        );
    }

    // POST: api/Booking
    [HttpPost]
    public async Task<IActionResult> CreateBooking(
        [FromBody] CreateBookingDto dto)
    {
        if (!TryGetUserId(out int userId))
            return Unauthorized();

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable
            );

        var eventItem = await _context.Events
            .FirstOrDefaultAsync(e =>
                e.Id == dto.EventId && e.IsPublished
            );

        if (eventItem == null)
            return NotFound(new { message = "Published event not found." });

        if (eventItem.EventDate <= DateTime.UtcNow)
            return BadRequest(new { message = "This event has already started or ended." });

        var existingBooking = await _context.Bookings
            .AnyAsync(b =>
                b.UserId == userId &&
                b.EventId == dto.EventId &&
                (b.Status == "Confirmed" || b.Status == "Waitlisted")
            );

        if (existingBooking)
            return BadRequest(new
            {
                message = "You already have an active booking for this event."
            });

        var status = eventItem.BookedSeats < eventItem.Capacity
            ? "Confirmed"
            : "Waitlisted";

        var booking = new Booking
        {
            UserId = userId,
            EventId = eventItem.Id,
            BookingDate = DateTime.UtcNow,
            Status = status
        };

        if (status == "Confirmed")
            eventItem.BookedSeats++;

        _context.Bookings.Add(booking);

        _context.Notifications.Add(new Notification
        {
            UserId = userId,
            Title = status == "Confirmed"
                ? "Booking Confirmed"
                : "Added to Waitlist",
            Message = status == "Confirmed"
                ? $"Your booking for {eventItem.Title} is confirmed."
                : $"You have been added to the waitlist for {eventItem.Title}.",
            Type = "Booking",
            CreatedAt = DateTime.UtcNow
        });

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return Ok(new
        {
            message = status == "Confirmed"
                ? "Booking confirmed successfully."
                : "Event is full. You have been added to the waitlist.",
            bookingId = booking.Id,
            eventId = eventItem.Id,
            eventTitle = eventItem.Title,
            status,
            bookedSeats = eventItem.BookedSeats,
            availableSeats = Math.Max(0, eventItem.Capacity - eventItem.BookedSeats)
        });
    }

    // PUT: api/Booking/{id}/cancel
    [HttpPut("{id:int}/cancel")]
    public async Task<IActionResult> CancelBooking(int id)
    {
        if (!TryGetUserId(out int userId))
            return Unauthorized();

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable
            );

        var booking = await _context.Bookings
            .Include(b => b.Event)
            .FirstOrDefaultAsync(b =>
                b.Id == id && b.UserId == userId
            );

        if (booking == null)
            return NotFound(new { message = "Booking not found." });

        if (booking.Status == "Cancelled")
            return BadRequest(new { message = "Booking is already cancelled." });

        if (booking.Status != "Confirmed" &&
            booking.Status != "Waitlisted")
        {
            return BadRequest(new
            {
                message = "This booking cannot be cancelled."
            });
        }

        if (booking.IsAttended == true)
            return BadRequest(new
            {
                message = "An attended booking cannot be cancelled."
            });

        if (booking.Event == null)
            return BadRequest(new { message = "Related event was not found." });

        var eventItem = booking.Event;
        var wasConfirmed = booking.Status == "Confirmed";

        booking.Status = "Cancelled";

        if (wasConfirmed)
        {
            if (eventItem.BookedSeats > 0)
                eventItem.BookedSeats--;

            var nextBooking = await _context.Bookings
                .Where(b =>
                    b.EventId == booking.EventId &&
                    b.Status == "Waitlisted"
                )
                .OrderBy(b => b.BookingDate)
                .ThenBy(b => b.Id)
                .FirstOrDefaultAsync();

            if (nextBooking != null)
            {
                nextBooking.Status = "Confirmed";
                eventItem.BookedSeats++;

                _context.Notifications.Add(new Notification
                {
                    UserId = nextBooking.UserId,
                    Title = "Waitlist Booking Confirmed",
                    Message = $"A seat is now available. Your booking for {eventItem.Title} is confirmed.",
                    Type = "Booking",
                    CreatedAt = DateTime.UtcNow
                });
            }
        }

        _context.Notifications.Add(new Notification
        {
            UserId = userId,
            Title = "Booking Cancelled",
            Message = $"Your booking for {eventItem.Title} has been cancelled.",
            Type = "Cancellation",
            CreatedAt = DateTime.UtcNow
        });

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return Ok(new
        {
            message = "Booking cancelled successfully.",
            bookingId = booking.Id,
            status = booking.Status,
            promotedWaitlistParticipant = wasConfirmed
        });
    }

    // GET: api/Booking/my-bookings
    [HttpGet("my-bookings")]
    public async Task<IActionResult> MyBookings()
    {
        if (!TryGetUserId(out int userId))
            return Unauthorized();

        var bookings = await _context.Bookings
            .AsNoTracking()
            .Where(b => b.UserId == userId)
            .Include(b => b.Event)
            .OrderByDescending(b => b.BookingDate)
            .Select(b => new
            {
                b.Id,
                b.EventId,
                EventTitle = b.Event!.Title,
                EventCategory = b.Event.Category,
                EventDate = b.Event.EventDate,
                EventLocation = b.Event.Location,
                b.BookingDate,
                b.Status,
                b.IsAttended,
                b.AttendanceMarkedAt
            })
            .ToListAsync();

        return Ok(bookings);
    }
}
