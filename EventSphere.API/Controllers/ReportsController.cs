
using System.Security.Claims;
using EventSphere.API.Data;
using EventSphere.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventSphere.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "SuperAdmin,EventOrganiser")]
public class ReportsController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public ReportsController(ApplicationDbContext context)
    {
        _context = context;
    }

    private IQueryable<Event> GetAuthorizedEvents()
    {
        var events = _context.Events.AsNoTracking();

        if (User.IsInRole(RoleConstants.SuperAdmin))
            return events;

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!int.TryParse(userId, out int organizerId))
            return events.Where(e => false);

        return events.Where(e => e.OrganizerId == organizerId);
    }

    // GET: api/Reports/dashboard
    [HttpGet("dashboard")]
    public async Task<IActionResult> GetDashboard()
    {
        var events = GetAuthorizedEvents();
        var eventIds = events.Select(e => e.Id);

        var bookings = _context.Bookings
            .AsNoTracking()
            .Where(b => eventIds.Contains(b.EventId));

        var totalEvents = await events.CountAsync();
        var publishedEvents = await events.CountAsync(e => e.IsPublished);
        var draftEvents = await events.CountAsync(e => !e.IsPublished);

        var totalBookings = await bookings.CountAsync();

        var confirmedBookings = await bookings.CountAsync(
            b => b.Status == "Confirmed");

        var cancelledBookings = await bookings.CountAsync(
            b => b.Status == "Cancelled");

        var waitlistedBookings = await bookings.CountAsync(
            b => b.Status == "Waitlisted");

        var attendedBookings = await bookings.CountAsync(
            b => b.IsAttended == true);

        var notAttendedBookings = await bookings.CountAsync(
            b => b.IsAttended == false);

        return Ok(new
        {
            totalEvents,
            publishedEvents,
            draftEvents,
            totalBookings,
            confirmedBookings,
            cancelledBookings,
            waitlistedBookings,
            attendedBookings,
            notAttendedBookings
        });
    }

    // GET: api/Reports/events
    [HttpGet("events")]
    public async Task<IActionResult> GetEventReports()
    {
        var events = GetAuthorizedEvents();

        var report = await events
            .OrderByDescending(e => e.CreatedAt)
            .Select(e => new
            {
                eventId = e.Id,
                eventTitle = e.Title,
                category = e.Category,
                eventDate = e.EventDate,
                capacity = e.Capacity,
                bookedSeats = e.BookedSeats,
                availableSeats = e.Capacity - e.BookedSeats,
                isPublished = e.IsPublished,

                totalBookings = _context.Bookings.Count(
                    b => b.EventId == e.Id),

                confirmedBookings = _context.Bookings.Count(
                    b => b.EventId == e.Id &&
                         b.Status == "Confirmed"),

                cancelledBookings = _context.Bookings.Count(
                    b => b.EventId == e.Id &&
                         b.Status == "Cancelled"),

                waitlistedBookings = _context.Bookings.Count(
                    b => b.EventId == e.Id &&
                         b.Status == "Waitlisted"),

                attendedBookings = _context.Bookings.Count(
                    b => b.EventId == e.Id &&
                         b.IsAttended == true),

                notAttendedBookings = _context.Bookings.Count(
                    b => b.EventId == e.Id &&
                         b.IsAttended == false)
            })
            .ToListAsync();

        return Ok(report);
    }
}
